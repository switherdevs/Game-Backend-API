namespace GameApi.Models;

public sealed class Character
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int ClassId { get; set; }
    public CharacterClass? CharacterClass { get; set; }
    public int Level { get; set; } = 1;
    public int Hp { get; set; }
    public int Attack { get; set; }
    public int Defense { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int AccountId { get; set; }
    public Account? Account { get; set; }
}
