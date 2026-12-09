using System.Security.Claims;
using GameApi.DTOs;
using GameApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameApi.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService authService, AuthTokenProtector tokenProtector) : ControllerBase
{
    /// <summary>
    /// Client native (Unity) không dùng được cookie HttpOnly nên vẫn nhận token trong JSON
    /// khi tự khai báo bằng header này. Mặc định (trình duyệt) = cookie-only.
    /// </summary>
    private bool IsNativeClient =>
        string.Equals(Request.Headers["X-Client-Type"].ToString(), "native", StringComparison.OrdinalIgnoreCase);

    [HttpPost("register")]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var account = await authService.RegisterAsync(request);
        return account is null
            ? Conflict(new { message = "Tên đăng nhập đã tồn tại" })
            : StatusCode(StatusCodes.Status201Created, account);
    }

    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var result = await authService.LoginAsync(request);
        if (result?.Token is null)
            return Unauthorized(new { message = "Sai tên đăng nhập hoặc mật khẩu" });

        // Client native: giữ hợp đồng cũ (token trong JSON, tự gắn Authorization: Bearer).
        if (IsNativeClient)
            return Ok(result);

        // Trình duyệt: token chỉ nằm trong cookie HttpOnly đã mã hoá AES-256-GCM.
        // Không trả token trong JSON để JS/DevTools không đọc được JWT thô.
        Response.Cookies.Append(
            AuthTokenProtector.CookieName,
            tokenProtector.Protect(result.Token),
            tokenProtector.CreateCookieOptions(Request));

        return Ok(new { username = result.Username, role = result.Role });
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(
            AuthTokenProtector.CookieName,
            tokenProtector.CreateCookieOptions(Request));

        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<AccountProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var accountId))
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var profile = await authService.GetProfileAsync(accountId);
        if (profile is null)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        return Ok(profile);
    }
}
