namespace GameApi.DTOs;

public sealed record CharacterClassResponse(
    int Id,
    string Name,
    int BaseHp,
    int BaseAttack,
    int BaseDefense,
    int HpPerLevel,
    int AttackPerLevel,
    int DefensePerLevel
);
