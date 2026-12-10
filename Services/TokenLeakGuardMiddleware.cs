using System.Text;
using Microsoft.Net.Http.Headers;

namespace GameApi.Services;

/// <summary>
/// Lưới an toàn cuối cùng cho mọi phản hồi HTTP:
/// 1. Quét và chặn Set-Cookie chứa JWT thô hoặc cookie phiên không hợp lệ.
/// 2. Redact body JSON qua TokenRedactor trước khi gửi ra client.
/// </summary>
public sealed class TokenLeakGuardMiddleware(
    RequestDelegate next,
    ILogger<TokenLeakGuardMiddleware> logger)
{
    private readonly RequestDelegate _next = next ?? throw new ArgumentNullException(nameof(next));
    private readonly ILogger<TokenLeakGuardMiddleware> _logger =
        logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var (httpContext, self) = ((HttpContext, TokenLeakGuardMiddleware))state;
            self.ScrubSetCookieHeaders(httpContext);
            return Task.CompletedTask;
        }, (context, this));

        var originalBody = context.Response.Body;
        await using var guard = new TokenGuardStream(originalBody, context, _logger);

        context.Response.Body = guard;
        try
        {
            await _next(context);
        }
        finally
        {
            context.Response.Body = originalBody;
        }

        try
        {
            await guard.FlushRedactedAsync(context.RequestAborted);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Token leak guard failed to flush a redacted response body: {Reason}",
                TokenRedactor.Redact(ex.Message));
        }
    }

    private void ScrubSetCookieHeaders(HttpContext context)
    {
        if (!context.Response.Headers.TryGetValue(HeaderNames.SetCookie, out var cookies)
            || cookies.Count == 0)
        {
            return;
        }

        var rewritten = new List<string>(cookies.Count);
        var changed = false;

        foreach (var cookie in cookies)
        {
            if (cookie is null)
                continue;

            if (ContainsRawJwt(cookie) || IsUnprotectedSessionCookie(cookie))
            {
                changed = true;
                _logger.LogCritical(
                    "Token leak guard blocked a Set-Cookie header containing unprotected or raw JWT token for {Method} {Path}.",
                    context.Request.Method,
                    TokenRedactor.Redact(context.Request.Path.Value));
                continue;
            }

            rewritten.Add(cookie);
        }

        if (!changed)
            return;

        context.Response.Headers[HeaderNames.SetCookie] = rewritten.ToArray();
    }

    private static bool IsUnprotectedSessionCookie(string setCookieHeader)
    {
        var trimmed = setCookieHeader.TrimStart();
        var cookieName = AuthTokenProtector.CookieName + "=";
        var cookieStart = trimmed.IndexOf(cookieName, StringComparison.Ordinal);
        if (cookieStart < 0)
            return false;

        var valueStart = cookieStart + cookieName.Length;
        var firstSemi = trimmed.IndexOf(';', valueStart);
        var rawValue = firstSemi >= 0
            ? trimmed[valueStart..firstSemi]
            : trimmed[valueStart..];

        // Cho phép xoá cookie (rỗng) hoặc giá trị opaque key_ do AuthTokenProtector cấp
        if (string.IsNullOrEmpty(rawValue))
            return false;

        return !rawValue.StartsWith(AuthTokenProtector.CookiePrefix, StringComparison.Ordinal);
    }

    private static bool ContainsRawJwt(string value)
    {
        if (!value.Contains("eyJ", StringComparison.Ordinal))
            return false;

        var index = value.IndexOf("eyJ", StringComparison.Ordinal);
        while (index >= 0)
        {
            var rest = value.AsSpan(index);
            var end = 0;
            var dots = 0;

            while (end < rest.Length && !char.IsWhiteSpace(rest[end]) && rest[end] != ';' && rest[end] != ',')
            {
                if (rest[end] == '.') dots++;
                end++;
            }

            if (dots == 2 && end > 20)
                return true;

            index = value.IndexOf("eyJ", index + 3, StringComparison.Ordinal);
        }

        return false;
    }

    private sealed class TokenGuardStream(
        Stream inner,
        HttpContext context,
        ILogger logger) : Stream
    {
        private readonly Stream _inner = inner;
        private readonly HttpContext _context = context;
        private readonly ILogger _logger = logger;

        private readonly MemoryStream _buffer = new();
        private bool _flushed;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
            => _buffer.Write(buffer, offset, count);

        public override void Write(ReadOnlySpan<byte> buffer)
            => _buffer.Write(buffer);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => _buffer.WriteAsync(buffer, offset, count, cancellationToken);

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
            => _buffer.WriteAsync(buffer, cancellationToken);

        public async Task FlushRedactedAsync(CancellationToken cancellationToken)
        {
            if (_flushed)
                return;
            _flushed = true;

            if (_buffer.Length == 0)
                return;

            _buffer.Position = 0;

            var contentType = _context.Response.ContentType;
            var isJson = !string.IsNullOrEmpty(contentType)
                && contentType.Contains("json", StringComparison.OrdinalIgnoreCase);

            if (!isJson)
            {
                await _buffer.CopyToAsync(_inner, cancellationToken);
                return;
            }

            string body;
            using (var reader = new StreamReader(
                       _buffer,
                       Encoding.UTF8,
                       detectEncodingFromByteOrderMarks: false,
                       bufferSize: 1024,
                       leaveOpen: true))
            {
                body = await reader.ReadToEndAsync(cancellationToken);
            }

            var redacted = TokenRedactor.Redact(body);
            if (!string.Equals(redacted, body, StringComparison.Ordinal))
            {
                _logger.LogCritical(
                    "Token leak guard redacted sensitive token material from a JSON response " +
                    "for {Method} {Path}.",
                    _context.Request.Method,
                    TokenRedactor.Redact(_context.Request.Path.Value));
            }

            var bytes = Encoding.UTF8.GetBytes(redacted);
            await _inner.WriteAsync(bytes, cancellationToken);
        }

        public override void Flush()
        {
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
            => Task.CompletedTask;

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _buffer.Dispose();
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await _buffer.DisposeAsync();
            await base.DisposeAsync();
        }
    }
}