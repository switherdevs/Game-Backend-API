namespace GameApi.Models;

public sealed class TopupPackage
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal PriceVnd { get; set; }
    public int BaseXu { get; set; }
    public int BonusXu { get; set; }
    public int TotalXu { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<TopupOrder> Orders { get; set; } = new List<TopupOrder>();
}
