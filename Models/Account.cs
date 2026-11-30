namespace GameApi.Models;

public sealed class Account
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string PasswordHash { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public int Balance { get; set; } = 0;
    public int RoleId { get; set; }
    public Role? Role { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Character> Characters { get; set; } = new List<Character>();
    public ICollection<TopupOrder> TopupOrders { get; set; } = new List<TopupOrder>();
    public ICollection<TopupOrder> ProcessedOrders { get; set; } = new List<TopupOrder>();
}
