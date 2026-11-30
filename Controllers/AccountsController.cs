using System.Security.Claims;
using GameApi.DTOs;
using GameApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class AccountsController(AuthService authService) : ControllerBase
{
    private int? CurrentAccountId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet("me")]
    public async Task<IActionResult> GetMe()
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var profile = await authService.GetProfileAsync(accountId);
        if (profile is null)
            return NotFound(new { message = "Không tìm thấy tài khoản" });

        return Ok(profile);
    }

    [HttpPut("me/password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (success, errorMessage) = await authService.ChangePasswordAsync(accountId, request);
        if (!success)
            return BadRequest(new { message = errorMessage });

        return NoContent();
    }
}
