using System.Security.Claims;
using GameApi.DTOs;
using GameApi.Models;
using GameApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameApi.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/[controller]")]
public sealed class AdminController(AdminService adminService) : ControllerBase
{
    private int? CurrentAccountId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet("topups")]
    public async Task<IActionResult> GetTopups([FromQuery] TopupStatus? status)
    {
        var orders = await adminService.GetOrdersAsync(status);
        return Ok(orders);
    }

    [HttpPut("topups/{id:int}/approve")]
    public async Task<IActionResult> ApproveTopup(int id)
    {
        if (CurrentAccountId is not { } adminId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (statusCode, errorMessage, order) = await adminService.ApproveOrderAsync(adminId, id);
        if (statusCode == 200)
            return Ok(order);

        return StatusCode(statusCode, new { message = errorMessage });
    }

    [HttpPut("topups/{id:int}/reject")]
    public async Task<IActionResult> RejectTopup(int id, [FromBody] RejectTopupRequest request)
    {
        if (CurrentAccountId is not { } adminId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (statusCode, errorMessage, order) = await adminService.RejectOrderAsync(adminId, id, request);
        if (statusCode == 200)
            return Ok(order);

        return StatusCode(statusCode, new { message = errorMessage });
    }

    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts()
    {
        var accounts = await adminService.GetAccountsAsync();
        return Ok(accounts);
    }

    [HttpGet("characters")]
    public async Task<IActionResult> GetCharacters()
    {
        var characters = await adminService.GetCharactersAsync();
        return Ok(characters);
    }

    [HttpDelete("characters/{id:int}")]
    public async Task<IActionResult> DeleteCharacter(int id)
    {
        var (success, errorMessage) = await adminService.DeleteCharacterAsync(id);
        if (!success)
            return NotFound(new { message = errorMessage });

        return NoContent();
    }
}
