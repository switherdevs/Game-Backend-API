using System.Security.Claims;
using GameApi.DTOs;
using GameApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController(
    AuthService authService,
    AuthTokenProtector tokenProtector) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var created = await authService.RegisterAsync(request);
        if (created is null)
            return Conflict(new { message = "Tên đăng nhập đã tồn tại." });

        return Ok(created);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var payload = await authService.LoginAsync(request);
        if (payload is null)
            return Unauthorized(new { message = "Sai tên đăng nhập hoặc mật khẩu." });

        // Ghi cookie HttpOnly chỉ chứa session key (key_<random>), giấu JWT ở server
        var cookieOptions = tokenProtector.CreateCookieOptions(Request);
        Response.Cookies.Append(
            AuthTokenProtector.CookieName,
            payload.SessionKey,
            cookieOptions);

        return Ok(new
        {
            username = payload.Username,
            role = payload.Role
        });
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        var existingCookie = Request.Cookies[AuthTokenProtector.CookieName];
        authService.Logout(existingCookie);

        var cookieOptions = tokenProtector.CreateCookieOptions(Request);
        cookieOptions.MaxAge = null;
        Response.Cookies.Delete(AuthTokenProtector.CookieName, cookieOptions);

        return Ok(new { message = "Đã đăng xuất." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idValue, out var accountId))
            return Unauthorized();

        var profile = await authService.GetProfileAsync(accountId);
        if (profile is null)
            return NotFound();

        return Ok(profile);
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idValue, out var accountId))
            return Unauthorized();

        var (success, errorMessage) = await authService.ChangePasswordAsync(accountId, request);
        if (!success)
            return BadRequest(new { message = errorMessage ?? "Đổi mật khẩu thất bại." });

        return Ok(new { message = "Đổi mật khẩu thành công." });
    }
}