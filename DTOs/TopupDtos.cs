using System.ComponentModel.DataAnnotations;

namespace GameApi.DTOs;

public sealed record TopupPackageResponse(
    int Id,
    string Name,
    decimal Price,
    int Xu,
    int BonusXu,
    int TotalXu
);

public sealed class CreateTopupRequest
{
    [Required(ErrorMessage = "Gói nạp không được để trống")]
    public int? PackageId { get; set; }
}

public sealed record TopupOrderResponse(
    int Id,
    string OrderCode,
    int PackageId,
    string PackageName,
    decimal Amount,
    int XuReceived,
    string TransferContent,
    string Status,
    string? Note,
    DateTime CreatedAt,
    DateTime? ProcessedAt
);
