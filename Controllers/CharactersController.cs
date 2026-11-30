using System.Security.Claims;
using GameApi.DTOs;
using GameApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameApi.Controllers;

[ApiController]
[Authorize]
[Route("api/characters")]
public sealed class CharactersController(CharacterService characterService) : ControllerBase
{
    private int? CurrentAccountId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CharacterResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        return Ok(await characterService.GetAllAsync(accountId));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<CharacterResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var character = await characterService.GetByIdAsync(accountId, id);
        return character is null ? NotFound(new { message = "Không tìm thấy nhân vật của bạn" }) : Ok(character);
    }

    [HttpPost]
    [ProducesResponseType<CharacterResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateCharacterRequest request)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (success, errorMessage, character) = await characterService.CreateAsync(accountId, request);
        if (!success)
            return BadRequest(new { message = errorMessage });

        return StatusCode(StatusCodes.Status201Created, character);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<CharacterResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Rename(int id, [FromBody] UpdateCharacterRequest request)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (success, errorMessage, character) = await characterService.RenameAsync(accountId, id, request);
        if (!success)
            return NotFound(new { message = errorMessage });

        return Ok(character);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (success, errorMessage) = await characterService.DeleteAsync(accountId, id);
        if (!success)
            return NotFound(new { message = errorMessage });

        return NoContent();
    }

    [HttpPost("{id:int}/level-up")]
    public async Task<IActionResult> LevelUp(int id)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (statusCode, errorMessage, character) = await characterService.LevelUpAsync(accountId, id);
        if (statusCode == 200)
            return Ok(character);

        return StatusCode(statusCode, new { message = errorMessage });
    }
}
