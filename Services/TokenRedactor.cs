using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace GameApi.Services;

/// <summary>
/// Lớp che (redact) TẬP TRUNG cho mọi dữ liệu xác thực trước khi ghi log hoặc trả về client.
/// </summary>
public static partial class TokenRedactor
{
    public const string RedactedPlaceholder = "[REDACTED]";

    // JWT thô: 3 phần base64url ngăn bởi dấu chấm, phần đầu bắt đầu bằng "eyJ"
    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]{2,}\.[A-Za-z0-9_\-]{2,}\.[A-Za-z0-9_\-]*",
        RegexOptions.CultureInvariant)]
    private static partial Regex JwtRegex();

    // Session key opaque lưu trong cookie: key_<base64url> (thiết kế hiện tại)
    // và sess_<payload> (định dạng cũ, giữ lại để che log/dữ liệu còn sót).
    [GeneratedRegex(@"(?:sess_|key_)[A-Za-z0-9_\-]{16,}", RegexOptions.CultureInvariant)]
    private static partial Regex ProtectedCookieRegex();

    // Header Authorization Bearer (hoặc Basic/Digest/khác)
    [GeneratedRegex(@"(?i)\b(Bearer|Basic|Digest)\s+[A-Za-z0-9\-._~+/=]{4,}", RegexOptions.CultureInvariant)]
    private static partial Regex AuthSchemeRegex();

    // Cặp tên=giá trị hoặc "tên": "giá trị" chứa token/session/secret
    [GeneratedRegex(
        @"(?i)\b(auth_token|access_token|id_token|refresh_token|session_id|sessionId|session|token|jwt|secret|credential|api_key|apiKey)\b\s*[:=]\s*""?([^""\s;,}&\[\]\u0001]{4,})",
        RegexOptions.CultureInvariant)]
    private static partial Regex NamedSecretRegex();

    // Marker do chính lớp này sinh ra — bảo vệ để không bị redact lặp
    [GeneratedRegex(@"\[REDACTED:[0-9a-f]{8}\]", RegexOptions.CultureInvariant)]
    private static partial Regex ExistingMarkerRegex();

    [GeneratedRegex(@"\u0001(\d+)\u0001", RegexOptions.CultureInvariant)]
    private static partial Regex MarkerPlaceholderRegex();

    /// <summary>
    /// Che toàn bộ token/bí mật xuất hiện trong một chuỗi bất kỳ (idempotent).
    /// </summary>
    public static string Redact(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return value ?? string.Empty;

        var markers = new List<string>();
        var guarded = ExistingMarkerRegex().Replace(value, match =>
        {
            markers.Add(match.Value);
            return $"\u0001{markers.Count - 1}\u0001";
        });

        var result = JwtRegex().Replace(guarded, static m => Fingerprint(m.Value));
        result = ProtectedCookieRegex().Replace(result, static m => Fingerprint(m.Value));
        result = AuthSchemeRegex().Replace(result, static m =>
        {
            var parts = m.Value.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 2 ? $"{parts[0]} {Fingerprint(parts[1])}" : Fingerprint(m.Value);
        });
        result = NamedSecretRegex().Replace(result, static m =>
        {
            var name = m.Groups[1].Value;
            var secret = m.Groups[2].Value;
            return $"{name}={Fingerprint(secret)}";
        });

        if (markers.Count == 0)
            return result;

        return MarkerPlaceholderRegex().Replace(result, match =>
        {
            var index = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            return index >= 0 && index < markers.Count ? markers[index] : match.Value;
        });
    }

    /// <summary>
    /// Che một giá trị token duy nhất. JWT thô luôn trả về &lt;redacted-jwt&gt;.
    /// </summary>
    public static string MaskToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return "<empty>";

        if (token.StartsWith("key_", StringComparison.Ordinal))
        {
            var payload = token["key_".Length..];
            return payload.Length <= 8
                ? "key_****"
                : $"key_{payload[..4]}...{payload[^4..]}";
        }

        if (token.StartsWith("sess_", StringComparison.Ordinal))
        {
            var payload = token["sess_".Length..];
            return payload.Length <= 8
                ? "sess_****"
                : $"sess_{payload[..4]}...{payload[^4..]}";
        }

        if (LooksLikeJwt(token))
            return "<redacted-jwt>";

        return token.Length <= 8
            ? "****"
            : $"{token[..4]}...{token[^4..]}";
    }

    /// <summary>Kiểm tra nhanh một chuỗi có phải JWT 3 phần hay không.</summary>
    public static bool LooksLikeJwt(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        if (!value.StartsWith("eyJ", StringComparison.Ordinal))
            return false;

        var dots = 0;
        foreach (var c in value)
        {
            if (c == '.') dots++;
        }

        return dots == 2;
    }

    /// <summary>Che một exception (message + stack trace) trước khi ghi log.</summary>
    public static string RedactException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return Redact(exception.ToString());
    }

    private static string Fingerprint(string token)
    {
        if (string.IsNullOrEmpty(token))
            return RedactedPlaceholder;

        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(token), hash);
        var hex = Convert.ToHexStringLower(hash[..4]);
        return $"[REDACTED:{hex}]";
    }
}