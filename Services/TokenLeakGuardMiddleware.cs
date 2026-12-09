using System.Text;
using Microsoft.Net.Http.Headers;

namespace GameApi.Services;

/// <summary>
/// Lưới an toàn cuối cùng cho mọi phản hồi HTTP:
/// 1. Quét và chặn Set-Cookie chứa JWT thô hoặc auth_token không hợp lệ (không phải key_*).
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

            if (ContainsRawJwt(cookie) || IsUnprotectedAuthTokenCookie(cookie))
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

    private static bool IsUnprotectedAuthTokenCookie(string setCookieHeader)
    {
        var prefix = AuthTokenProtector.CookieName + "=";
        if (!setCookieHeader.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        var firstSemi = setCookieHeader.IndexOf(';');
        var rawValue = firstSemi >= 0
            ? setCookieHeader[prefix.Length..firstSemi]
            : setCookieHeader[prefix.Length..];

        // Cho phép xoá cookie (rỗng) hoặc giá trị opaque key_ do AuthTokenProtector cấp
        if (string.IsNullOrEmpty(rawValue))
            return false;

        return !rawValue.StartsWith(AuthTokenProtector.CookiePrefix, StringComparison.Ordinal);
    }

    private static bool ContainsRawJwt(string value)
    {
        if (value.Contains("eyJ", StringComparison.Ordinal))
        {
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

                if (dots >= 1 && end > 12)
                    return true;

                index = value.IndexOf("eyJ", index + 3, StringComparison.Ordinal);
            }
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

        private MemoryStream? _buffer = new();
        private bool _decided;
        private bool _passthrough;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        private void Decide()
        {
            if (_decided)
                return;
            _decided = true;

            var contentType = _context.Response.ContentType;
            var isJson = !string.IsNullOrEmpty(contentType)
                && contentType.Contains("json", StringComparison.OrdinalIgnoreCase);

            if (!isJson)
                _passthrough = true;
        }

        public override void Write(byte[] buffer, int offset, int count)
            => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Decide();
            Buffer(buffer);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
            => WriteAsyncCoreAsync(buffer, cancellationToken);

        private async ValueTask WriteAsyncCoreAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken)
        {
            Decide();

            if (_passthrough)
            {
                await DrainBufferAsync(redact: false, cancellationToken);
                await _inner.WriteAsync(buffer, cancellationToken);
                return;
            }

            Buffer(buffer.Span);
        }

        private void Buffer(ReadOnlySpan<byte> buffer)
        {
            _buffer ??= new MemoryStream();
            _buffer.Write(buffer);
        }

        private async Task DrainBufferAsync(bool redact, CancellationToken cancellationToken)
        {
            if (_buffer is null || _buffer.Length == 0)
                return;

            _buffer.Position = 0;

            if (!redact)
            {
                await _buffer.CopyToAsync(_inner, cancellationToken);
                _buffer.SetLength(0);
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

            await _inner.WriteAsync(Encoding.UTF8.GetBytes(redacted), cancellationToken);
            _buffer.SetLength(0);
        }

        public async Task FlushRedactedAsync(CancellationToken cancellationToken)
        {
            if (_passthrough)
            {
                await DrainBufferAsync(redact: false, cancellationToken);
                return;
            }

            await DrainBufferAsync(redact: true, cancellationToken);
        }

        public override void Flush()
        {
        }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            await DrainBufferAsync(redact: !_passthrough, cancellationToken);
            await _inner.FlushAsync(cancellationToken);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _buffer?.Dispose();
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            if (_buffer is not null)
                await _buffer.DisposeAsync();
            await base.DisposeAsync();
        }
    }
}