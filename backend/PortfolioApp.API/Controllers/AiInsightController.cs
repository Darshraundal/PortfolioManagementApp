using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PortfolioApp.API.Helpers;
using PortfolioApp.API.Models.DTOs.AiInsight;
using PortfolioApp.API.Services;

namespace PortfolioApp.API.Controllers;

[Authorize]
[ApiController]
[Route("api/insights")]
public class AiInsightController : ControllerBase
{
    private readonly AiInsightService _insightService;
    private readonly JwtHelper _jwt;

    public AiInsightController(AiInsightService insightService, JwtHelper jwt)
    {
        _insightService = insightService;
        _jwt = jwt;
    }

    [HttpGet("usage")]
    public async Task<IActionResult> GetUsage()
    {
        var userId = _jwt.GetUserId(User);
        var usage = await _insightService.GetUsageAsync(userId);
        return Ok(usage);
    }

    [HttpPost("generate")]
    public async Task<IActionResult> Generate([FromBody] GenerateInsightRequestDto request)
    {
        var userId = _jwt.GetUserId(User);
        try
        {
            var result = await _insightService.GenerateAsync(userId, request.InsightType);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
