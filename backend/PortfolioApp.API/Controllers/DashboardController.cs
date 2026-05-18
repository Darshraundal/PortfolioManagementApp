using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PortfolioApp.API.Helpers;
using PortfolioApp.API.Services;

namespace PortfolioApp.API.Controllers;

[Authorize]
[ApiController]
[Route("api/dashboard")]
public class DashboardController : ControllerBase
{
    private readonly DashboardService _dashboardService;
    private readonly JwtHelper _jwt;

    public DashboardController(DashboardService dashboardService, JwtHelper jwt)
    {
        _dashboardService = dashboardService;
        _jwt = jwt;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary()
    {
        var userId = _jwt.GetUserId(User);
        var summary = await _dashboardService.GetSummaryAsync(userId);
        return Ok(summary);
    }

    [HttpGet("fund-monthly-breakdown")]
    public async Task<IActionResult> GetFundMonthlyBreakdown()
    {
        var userId = _jwt.GetUserId(User);
        var data = await _dashboardService.GetFundMonthlyBreakdownAsync(userId);
        return Ok(data);
    }
}
