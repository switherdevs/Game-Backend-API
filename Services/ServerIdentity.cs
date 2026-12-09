using System.Security.Cryptography;

namespace GameApi.Services;

/// <summary>
/// Danh tính của tiến trình server, sinh mới mỗi lần khởi động.
/// Mọi token phát ra đều mang giá trị này; sau khi restart, giá trị cũ không còn
/// khớp nên token cũ bị từ chối (401) — đáp ứng yêu cầu "server-restart invalidation".
/// </summary>
public sealed class ServerIdentity
{
    /// <summary>128-bit ngẫu nhiên, mã hoá Base64Url để nhét vừa claim JWT.</summary>
    public string Id { get; } = Base64UrlEncode(RandomNumberGenerator.GetBytes(16));

    /// <summary>Thời điểm tiến trình khởi động (UTC) — hữu ích cho log/audit.</summary>
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
