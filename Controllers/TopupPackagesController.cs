using GameApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace GameApi.Controllers;

[ApiController]
[Route("api/topup-packages")]
public sealed class TopupPackagesController(TopupService topupService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var packages = await topupService.GetPackagesAsync();
        return Ok(packages);
    }
}
