using System.ComponentModel.DataAnnotations;

namespace GameApi.DTOs;

public sealed record AdminTopupResponse(
    int Id,
    string OrderCode,
    int AccountId,
    string Username,
    string AccountCode,
    int PackageId,
    string PackageName,
    decimal Amount,
    int XuReceived,
    string TransferContent,
    string Status,
    string? Note,
    DateTime CreatedAt,
    DateTime? ProcessedAt,
    int? ProcessedById
);

public sealed class RejectTopupRequest
{
    [Required(ErrorMessage = "Lý do từ chối không được để trống")]
    [StringLength(255, MinimumLength = 3, ErrorMessage = "Lý do từ chối phải từ 3 đến 255 ký tự")]
    public string Note { get; set; } = string.Empty;
}

public sealed record AdminAccountResponse(
    int Id,
    string Username,
    string Role,
    string AccountCode,
    int Balance,
    int CharacterCount,
    DateTime CreatedAt
);

public sealed record AdminCharacterResponse(
    int Id,
    string Name,
    int ClassId,
    string ClassName,
    int Level,
    int Hp,
    int Attack,
    int Defense,
    int AccountId,
    string OwnerUsername,
    DateTime CreatedAt
);
