using System.Security.Claims;
using GameApi.DTOs;
using GameApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class TopupsController(TopupService topupService) : ControllerBase
{
    private int? CurrentAccountId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpPost]
    public async Task<IActionResult> CreateOrder([FromBody] CreateTopupRequest request)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (statusCode, errorMessage, order) = await topupService.CreateOrderAsync(accountId, request);
        if (statusCode == 201)
            return StatusCode(StatusCodes.Status201Created, order);

        return StatusCode(statusCode, new { message = errorMessage });
    }

    [HttpGet]
    [HttpGet("history")]
    public async Task<IActionResult> GetHistory()
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var history = await topupService.GetHistoryAsync(accountId);
        return Ok(history);
    }

    [HttpPut("{id:int}/cancel")]
    public async Task<IActionResult> CancelOrder(int id)
    {
        if (CurrentAccountId is not { } accountId)
            return Unauthorized(new { message = "Chưa đăng nhập" });

        var (statusCode, errorMessage, order) = await topupService.CancelOrderAsync(accountId, id);
        if (statusCode == 200)
            return Ok(order);

        return StatusCode(statusCode, new { message = errorMessage });
    }
}
