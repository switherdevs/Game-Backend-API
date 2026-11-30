using GameApi.Data;
using GameApi.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ClassesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var classes = await db.CharacterClasses
            .OrderBy(c => c.Id)
            .Select(c => new CharacterClassResponse(
                c.Id,
                c.Name,
                c.BaseHp,
                c.BaseAttack,
                c.BaseDefense,
                c.HpPerLevel,
                c.AttackPerLevel,
                c.DefensePerLevel
            ))
            .ToListAsync();

        return Ok(classes);
    }
}
