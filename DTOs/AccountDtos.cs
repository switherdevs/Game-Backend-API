using System.ComponentModel.DataAnnotations;

namespace GameApi.DTOs;

public sealed record AccountProfileResponse(
    int Id,
    string Username,
    string Role,
    string AccountCode,
    int Balance,
    DateTime CreatedAt
);

public sealed class ChangePasswordRequest
{
    [Required(ErrorMessage = "Mật khẩu hiện tại không được để trống")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mật khẩu mới không được để trống")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu mới phải từ 6 đến 100 ký tự")]
    public string NewPassword { get; set; } = string.Empty;
}
