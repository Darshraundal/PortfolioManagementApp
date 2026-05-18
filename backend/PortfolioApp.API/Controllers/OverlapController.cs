using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PortfolioApp.API.Models.DTOs.Overlap;
using PortfolioApp.API.Services;

namespace PortfolioApp.API.Controllers;

[Authorize]
[ApiController]
[Route("api/overlap")]
public class OverlapController : ControllerBase
{
    private readonly OverlapService _overlapService;

    public OverlapController(OverlapService overlapService)
    {
        _overlapService = overlapService;
    }

    [HttpPost("analyze")]
    public async Task<IActionResult> Analyze([FromBody] OverlapRequestDto request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _overlapService.AnalyzeAsync(request.SchemeCodes);
        return Ok(result);
    }

    [HttpPost("seed")]
    public async Task<IActionResult> SeedFundData()
    {
        var seeded = await _overlapService.SeedFundHoldingsAsync();
        return Ok(new
        {
            seeded,
            message = seeded == 0
                ? "All fund data already seeded."
                : $"{seeded} fund(s) seeded successfully.",
            availableFunds = new[]
            {
                new { schemeCode = "118473", name = "Bandhan ELSS Tax Saver Fund" },
                new { schemeCode = "152925", name = "Groww Nifty India Defence ETF FOF" },
                new { schemeCode = "118968", name = "HDFC Balanced Advantage Fund" },
                new { schemeCode = "118950", name = "HDFC Focused Fund" },
                new { schemeCode = "118989", name = "HDFC Mid Cap Opportunities Fund" },
                new { schemeCode = "120586", name = "ICICI Prudential Large Cap Fund" },
                new { schemeCode = "143874", name = "ICICI Prudential Pharma PHD Fund" },
                new { schemeCode = "135781", name = "Mirae Asset ELSS Tax Saver Fund" },
                new { schemeCode = "127042", name = "Motilal Oswal Midcap Fund" },
                new { schemeCode = "145552", name = "Motilal Oswal Nasdaq 100 FOF" },
                new { schemeCode = "118650", name = "Nippon India Multi Cap Fund" },
                new { schemeCode = "118778", name = "Nippon India Small Cap Fund" },
                new { schemeCode = "120841", name = "quant Mid Cap Fund" },
                new { schemeCode = "120503", name = "HDFC Mid-Cap Opportunities Fund (Regular)" },
                new { schemeCode = "120465", name = "Parag Parikh Flexi Cap Fund" },
                new { schemeCode = "119597", name = "Axis Bluechip Fund" },
                new { schemeCode = "118701", name = "Mirae Asset Large Cap Fund (Regular)" },
                new { schemeCode = "120716", name = "ICICI Prudential Bluechip Fund" },
            }
        });
    }
}
