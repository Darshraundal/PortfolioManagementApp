using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PortfolioApp.API.Services;

namespace PortfolioApp.API.Controllers;

[Authorize]
[ApiController]
[Route("api/mf")]
public class MfSchemeController : ControllerBase
{
    private readonly MfApiService _mfApi;

    public MfSchemeController(MfApiService mfApi)
    {
        _mfApi = mfApi;
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string q)
    {
        var results = await _mfApi.SearchSchemesAsync(q);
        return Ok(results);
    }

    [HttpGet("{schemeCode}")]
    public async Task<IActionResult> GetDetail(string schemeCode)
    {
        var detail = await _mfApi.GetSchemeDetailAsync(schemeCode);
        if (detail == null) return NotFound();
        return Ok(detail);
    }

    [HttpGet("status")]
    public async Task<IActionResult> GetStatus()
    {
        var (count, isFullyLoaded) = await _mfApi.GetStatusAsync();
        return Ok(new { count, isFullyLoaded });
    }

    [HttpPost("import-all")]
    public async Task<IActionResult> ImportAll()
    {
        var imported = await _mfApi.ImportAllSchemesAsync();
        var (total, _) = await _mfApi.GetStatusAsync();
        return Ok(new
        {
            imported,
            total,
            message = imported == 0
                ? $"Already up-to-date — {total} fund names in database."
                : $"{imported} fund names imported. {total} total in database."
        });
    }
}
