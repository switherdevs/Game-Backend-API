using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace GameApi.Services;

/// <summary>
/// Quản lý phiên xác thực bằng Opaque Session Key (<c>key_&lt;random&gt;</c>):
/// client chỉ giữ key ngẫu nhiên, còn JWT gốc được lưu trong bộ nhớ server
/// gắn với <see cref="ServerIdentity"/> và thời hạn sống.
/// </summary>
public sealed class AuthTokenProtector
{
    public const string CookieName = "auth_token";
    public const string CookiePrefix = "key_";

    private const int KeyRandomBytes = 32;
    private const int MaxActiveKeys = 100_000;
    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(1);

    private readonly ConcurrentDictionary<string, SessionEntry> _sessions = new(StringComparer.Ordinal);
    private readonly ServerIdentity _serverIdentity;
    private readonly ILogger<AuthTokenProtector> _logger;

    private sealed record SessionEntry(string Jwt, string ServerId, DateTimeOffset ExpiresAt);

    public AuthTokenProtector(
        ServerIdentity serverIdentity,
        ILogger<AuthTokenProtector> logger)
    {
        _serverIdentity = serverIdentity ?? throw new ArgumentNullException(nameof(serverIdentity));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Che key/token khi ghi log thông qua nguồn che token thống nhất.</summary>
    public static string MaskToken(string? token) => TokenRedactor.MaskToken(token);

    /// <summary>Tạo key ngẫu nhiên ánh xạ tới JWT trên server và trả về <c>key_&lt;base64url&gt;</c>.</summary>
    public string Protect(string token)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);

        CleanupExpiredOrOverflow();

        var randomBytes = RandomNumberGenerator.GetBytes(KeyRandomBytes);
        var opaqueKey = CookiePrefix + ToBase64Url(randomBytes);
        var entry = new SessionEntry(
            Jwt: token,
            ServerId: _serverIdentity.Id,
            ExpiresAt: DateTimeOffset.UtcNow.Add(DefaultLifetime));

        _sessions[opaqueKey] = entry;
        return opaqueKey;
    }

    /// <summary>
    /// Tra cứu key và trả về JWT nội bộ nếu key tồn tại, chưa hết hạn
    /// và thuộc đúng <see cref="ServerIdentity"/> hiện tại.
    /// </summary>
    public string? TryUnprotect(string? cookieValue)
    {
        if (string.IsNullOrWhiteSpace(cookieValue))
        {
            _logger.LogDebug(
                "Auth key rejected: missing or blank value ({MaskedValue}).",
                MaskToken(cookieValue));
            return null;
        }

        if (!cookieValue.StartsWith(CookiePrefix, StringComparison.Ordinal))
        {
            _logger.LogDebug(
                "Auth key rejected: invalid prefix ({MaskedValue}).",
                MaskToken(cookieValue));
            return null;
        }

        if (!_sessions.TryGetValue(cookieValue, out var entry))
        {
            _logger.LogDebug(
                "Auth key rejected: unknown or revoked session key ({MaskedValue}).",
                MaskToken(cookieValue));
            return null;
        }

        if (DateTimeOffset.UtcNow >= entry.ExpiresAt)
        {
            _sessions.TryRemove(cookieValue, out _);
            _logger.LogDebug(
                "Auth key rejected: expired session key ({MaskedValue}).",
                MaskToken(cookieValue));
            return null;
        }

        if (!AuthService.IsSameServerIdentity(entry.ServerId, _serverIdentity.Id))
        {
            _sessions.TryRemove(cookieValue, out _);
            _logger.LogDebug(
                "Auth key rejected: issued by a previous server process ({MaskedValue}).",
                MaskToken(cookieValue));
            return null;
        }

        if (!TokenRedactor.LooksLikeJwt(entry.Jwt))
        {
            _sessions.TryRemove(cookieValue, out _);
            _logger.LogDebug(
                "Auth key rejected: stored payload is not a valid JWT ({MaskedValue}).",
                MaskToken(cookieValue));
            return null;
        }

        return entry.Jwt;
    }

    /// <summary>Thu hồi ngay một session key khi người dùng đăng xuất.</summary>
    public void Revoke(string? cookieValue)
    {
        if (string.IsNullOrWhiteSpace(cookieValue))
            return;

        if (_sessions.TryRemove(cookieValue, out _))
        {
            _logger.LogDebug("Revoked session key ({MaskedValue}).", MaskToken(cookieValue));
        }
    }

    /// <summary>Tạo CookieOptions HttpOnly dùng chung khi cấp hoặc xoá cookie.</summary>
    /// <remarks>
    /// Cookie phải gửi được từ Frontend (ví dụ <c>http://localhost:3000</c>) tới API.
    /// Khi API nằm ở host khác Frontend (ví dụ <c>http://127.0.0.1:5254</c>) thì cookie là
    /// cross-site, nên bắt buộc <c>SameSite=None</c> và kèm <c>Secure</c> — trình duyệt
    /// chấp nhận <c>Secure</c> trên loopback dù scheme là http (đã kiểm chứng Chromium/Edge).
    /// Khi API cùng host Frontend thì giữ <c>SameSite=Lax</c> như trước.
    /// </remarks>
    public CookieOptions CreateCookieOptions(HttpRequest request)
    {
        var crossSite = IsCrossSite(request);

        return new CookieOptions
        {
            HttpOnly = true,
            // SameSite=None bắt buộc phải có Secure, nếu thiếu trình duyệt sẽ loại bỏ cookie.
            Secure = request.IsHttps || crossSite,
            SameSite = crossSite ? SameSiteMode.None : SameSiteMode.Lax,
            Path = "/",
            MaxAge = DefaultLifetime,
            IsEssential = true
        };
    }

    /// <summary>
    /// Cookie có phải cross-site không: so host của API với host của origin đang gọi.
    /// </summary>
    /// <remarks>
    /// Phải so với <c>Origin</c> thật của request, KHÔNG so với danh sách origin được phép —
    /// nếu không, khi API và Frontend cùng host (đều nằm trong danh sách) sẽ bị nhận nhầm
    /// là same-site và cookie bị đặt <c>SameSite=Lax</c> nên trình duyệt không gửi kèm.
    /// </remarks>
    public static bool IsCrossSite(HttpRequest request)
    {
        var apiHost = request.Host.Host;
        if (string.IsNullOrEmpty(apiHost))
            return false;

        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin) || !Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
            return false; // Không có Origin => request cùng origin (hoặc không phải trình duyệt).

        return !string.Equals(originUri.Host, apiHost, StringComparison.OrdinalIgnoreCase);
    }

    private void CleanupExpiredOrOverflow()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var pair in _sessions)
        {
            if (now >= pair.Value.ExpiresAt)
            {
                _sessions.TryRemove(pair.Key, out _);
            }
        }

        if (_sessions.Count >= MaxActiveKeys)
        {
            // Xoá bớt các key sớm hết hạn nhất để giữ bộ nhớ ổn định
            var oldestKeys = _sessions
                .OrderBy(static p => p.Value.ExpiresAt)
                .Take(_sessions.Count - MaxActiveKeys + 1)
                .Select(static p => p.Key)
                .ToArray();

            foreach (var key in oldestKeys)
            {
                _sessions.TryRemove(key, out _);
            }
        }
    }

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}