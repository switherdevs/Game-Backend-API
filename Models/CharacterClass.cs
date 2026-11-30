namespace GameApi.Models;

public sealed class CharacterClass
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int BaseHp { get; set; }
    public int BaseAttack { get; set; }
    public int BaseDefense { get; set; }
    public int HpPerLevel { get; set; }
    public int AttackPerLevel { get; set; }
    public int DefensePerLevel { get; set; }

    public ICollection<Character> Characters { get; set; } = new List<Character>();
}
