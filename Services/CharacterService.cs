using GameApi.Data;
using GameApi.DTOs;
using GameApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GameApi.Services;

public sealed class CharacterService(AppDbContext db)
{
    public static (int Hp, int Attack, int Defense) CalculateStats(CharacterClass c, int level)
    {
        var levelOffset = level - 1;
        var hp = c.BaseHp + levelOffset * c.HpPerLevel;
        var attack = c.BaseAttack + levelOffset * c.AttackPerLevel;
        var defense = c.BaseDefense + levelOffset * c.DefensePerLevel;
        return (hp, attack, defense);
    }

    public async Task<(bool Success, string? ErrorMessage, CharacterResponse? Character)> CreateAsync(int accountId, CreateCharacterRequest request)
    {
        var characterClass = await db.CharacterClasses.FindAsync(request.ClassId);
        if (characterClass is null)
            return (false, "Lớp nhân vật không tồn tại", null);

        var stats = CalculateStats(characterClass, 1);
        var character = new Character
        {
            Name = request.Name.Trim(),
            ClassId = characterClass.Id,
            CharacterClass = characterClass,
            Level = 1,
            Hp = stats.Hp,
            Attack = stats.Attack,
            Defense = stats.Defense,
            AccountId = accountId
        };

        db.Characters.Add(character);
        await db.SaveChangesAsync();

        return (true, null, ToResponse(character));
    }

    public async Task<IReadOnlyList<CharacterResponse>> GetAllAsync(int accountId) =>
        await db.Characters
            .Include(c => c.CharacterClass)
            .Where(c => c.AccountId == accountId)
            .OrderBy(c => c.Id)
            .Select(c => ToResponse(c))
            .ToListAsync();

    public async Task<CharacterResponse?> GetByIdAsync(int accountId, int characterId)
    {
        var character = await db.Characters
            .Include(c => c.CharacterClass)
            .SingleOrDefaultAsync(c => c.Id == characterId && c.AccountId == accountId);

        return character is null ? null : ToResponse(character);
    }

    public async Task<(bool Success, string? ErrorMessage, CharacterResponse? Character)> RenameAsync(int accountId, int characterId, UpdateCharacterRequest request)
    {
        var character = await db.Characters
            .Include(c => c.CharacterClass)
            .SingleOrDefaultAsync(c => c.Id == characterId && c.AccountId == accountId);

        if (character is null)
            return (false, "Không tìm thấy nhân vật của bạn", null);

        character.Name = request.Name.Trim();
        await db.SaveChangesAsync();

        return (true, null, ToResponse(character));
    }

    public async Task<(bool Success, string? ErrorMessage)> DeleteAsync(int accountId, int characterId)
    {
        var character = await db.Characters.SingleOrDefaultAsync(c => c.Id == characterId && c.AccountId == accountId);
        if (character is null)
            return (false, "Không tìm thấy nhân vật của bạn");

        db.Characters.Remove(character);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(int StatusCode, string? ErrorMessage, CharacterResponse? Character)> LevelUpAsync(int accountId, int characterId)
    {
        var character = await db.Characters
            .Include(c => c.CharacterClass)
            .SingleOrDefaultAsync(c => c.Id == characterId && c.AccountId == accountId);

        if (character is null)
            return (404, "Không tìm thấy nhân vật của bạn", null);

        if (character.Level >= 100)
            return (409, "Nhân vật đã đạt cấp tối đa (100)", null);

        character.Level++;
        var stats = CalculateStats(character.CharacterClass!, character.Level);
        character.Hp = stats.Hp;
        character.Attack = stats.Attack;
        character.Defense = stats.Defense;

        await db.SaveChangesAsync();

        return (200, null, ToResponse(character));
    }

    public static CharacterResponse ToResponse(Character c) =>
        new(
            c.Id,
            c.Name,
            c.ClassId,
            c.CharacterClass?.Name ?? string.Empty,
            c.Level,
            c.Hp,
            c.Attack,
            c.Defense,
            c.AccountId,
            c.CreatedAt
        );
}
