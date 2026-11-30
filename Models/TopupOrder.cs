namespace GameApi.Models;

public sealed class TopupOrder
{
    public int Id { get; set; }
    public required string OrderCode { get; set; }
    public int AccountId { get; set; }
    public Account? Account { get; set; }
    public int PackageId { get; set; }
    public TopupPackage? Package { get; set; }
    public decimal AmountVnd { get; set; }
    public int TotalXu { get; set; }
    public TopupStatus Status { get; set; } = TopupStatus.Pending;
    public string? Note { get; set; }
    public int? ProcessedById { get; set; }
    public Account? ProcessedByAccount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
}
