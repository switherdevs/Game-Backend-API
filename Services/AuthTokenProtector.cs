using System.Security.Cryptography;
using System.Text;

namespace GameApi.Services;

/// <summary>
/// Mã hoá giá trị cookie <c>auth_token</c> bằng AES-256-GCM, dẫn xuất khoá qua HKDF-SHA256
/// và gắn <c>ServerIdentity</c> để vô hiệu hoá cookie cũ sau khi server khởi động lại.
/// </summary>
public sealed class AuthTokenProtector
{
    public const string CookieName = "auth_token";
    public const string CookiePrefix = "sess_";

    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;

    private static readonly byte[] CookieSalt = Encoding.UTF8.GetBytes("GameApi.auth_token.salt.v1");
    private static readonly byte[] CookieInfo = Encoding.UTF8.GetBytes("GameApi.auth_token.aes-256-gcm.v1");

    private readonly byte[] _key;
    private readonly ServerIdentity _serverIdentity;
    private readonly ILogger<AuthTokenProtector> _logger;

    public AuthTokenProtector(
        IConfiguration configuration,
        ServerIdentity serverIdentity,
        ILogger<AuthTokenProtector> logger)
    {
        // Lưu tham chiếu ServerIdentity và logger để kiểm tra phiên theo tiến trình server
        _serverIdentity = serverIdentity;
        _logger = logger;

        // Lấy Jwt:Key từ cấu hình và dẫn xuất khoá mã hoá 32 byte riêng biệt qua HKDF-SHA256
        var jwtKey = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        _key = DeriveKey(jwtKey);
    }

    /// <summary>Dẫn xuất khoá AES-256 32 byte từ Jwt:Key theo chuẩn HKDF-SHA256.</summary>
    private static byte[] DeriveKey(string jwtKey)
    {
        var ikm = Encoding.UTF8.GetBytes(jwtKey);
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, KeySize, CookieSalt, CookieInfo);
    }

    /// <summary>Bọc JWT thành giá trị cookie dạng <c>sess_&lt;base64url&gt;</c> kèm ServerIdentity.</summary>
    public string Protect(string jwt)
    {
        // Ghép serverId hiện tại với jwt để ràng buộc token vào đúng lần chạy server này
        var plaintext = Encoding.UTF8.GetBytes($"{_serverIdentity.Id}|{jwt}");
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        // Mã hoá dữ liệu và sinh thẻ xác thực toàn vẹn (tag) bằng AES-256-GCM
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        // Đóng gói [nonce (12B) + tag (16B) + ciphertext] vào một mảng byte duy nhất
        var envelope = new byte[NonceSize + TagSize + ciphertext.Length];
        nonce.CopyTo(envelope, 0);
        tag.CopyTo(envelope, NonceSize);
        ciphertext.CopyTo(envelope, NonceSize + TagSize);

        return CookiePrefix + Base64UrlEncode(envelope);
    }

    /// <summary>
    /// Giải mã cookie và đối chiếu ServerIdentity. Trả về null nếu dữ liệu hỏng,
    /// bị sửa đổi hoặc thuộc về lần chạy server trước đó.
    /// </summary>
    public string? TryUnprotect(string? cookieValue)
    {
        // Từ chối sớm nếu rỗng hoặc không bắt đầu bằng tiền tố sess_
        if (string.IsNullOrWhiteSpace(cookieValue)
            || !cookieValue.StartsWith(CookiePrefix, StringComparison.Ordinal))
        {
            return null;
        }

        byte[] envelope;
        try
        {
            // Cắt bỏ tiền tố sess_ và giải mã Base64Url về mảng byte đóng gói
            envelope = Base64UrlDecode(cookieValue[CookiePrefix.Length..]);
        }
        catch (FormatException)
        {
            return null;
        }

        // Độ dài tối thiểu phải lớn hơn 12 byte nonce + 16 byte tag
        if (envelope.Length <= NonceSize + TagSize)
            return null;

        var nonce = envelope.AsSpan(0, NonceSize);
        var tag = envelope.AsSpan(NonceSize, TagSize);
        var ciphertext = envelope.AsSpan(NonceSize + TagSize);
        var plaintext = new byte[ciphertext.Length];

        try
        {
            // Giải mã và xác thực tag; nếu bị sửa đổi sẽ ném CryptographicException
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
        }
        catch (CryptographicException)
        {
            return null;
        }

        // Tách serverId và jwt từ chuỗi "{serverIdentity}|{jwt}"
        var decoded = Encoding.UTF8.GetString(plaintext);
        var separator = decoded.IndexOf('|');
        if (separator <= 0)
            return null;

        var tokenServerId = decoded[..separator];
        var currentServerIdBytes = Encoding.UTF8.GetBytes(_serverIdentity.Id);
        var tokenServerIdBytes = Encoding.UTF8.GetBytes(tokenServerId);

        // So sánh hằng thời gian để chống timing attack khi kiểm tra ServerIdentity
        if (!CryptographicOperations.FixedTimeEquals(tokenServerIdBytes, currentServerIdBytes))
        {
            _logger.LogDebug("Rejected auth cookie issued by a previous server process.");
            return null;
        }

        return decoded[(separator + 1)..];
    }

    /// <summary>Tạo thuộc tính cookie HttpOnly dùng chung khi cấp hoặc xoá cookie.</summary>
    public CookieOptions CreateCookieOptions(HttpRequest request) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        IsEssential = true
    };

    // Chuyển mảng byte nhị phân sang chuỗi Base64Url không có ký tự '=' padding
    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // Khôi phục chuỗi Base64Url về mảng byte nhị phân
    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded += (padded.Length % 4) switch
        {
            2 => "==",
            3 => "=",
            0 => string.Empty,
            _ => throw new FormatException()
        };
        return Convert.FromBase64String(padded);
    }
}