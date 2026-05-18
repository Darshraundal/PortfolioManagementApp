using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PortfolioApp.API.Helpers;
using PortfolioApp.API.Models.DTOs.Investment;
using PortfolioApp.API.Services;

namespace PortfolioApp.API.Controllers;

[Authorize]
[ApiController]
[Route("api/investments")]
public class InvestmentController : ControllerBase
{
    private readonly InvestmentService _investmentService;
    private readonly CasParserClient _casParser;
    private readonly FundHoldingsService _fundHoldings;
    private readonly JwtHelper _jwt;

    public InvestmentController(
        InvestmentService investmentService,
        CasParserClient casParser,
        FundHoldingsService fundHoldings,
        JwtHelper jwt)
    {
        _investmentService = investmentService;
        _casParser = casParser;
        _fundHoldings = fundHoldings;
        _jwt = jwt;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var userId = _jwt.GetUserId(User);
        var investments = await _investmentService.GetAllAsync(userId);
        return Ok(investments);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInvestmentDto request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var userId = _jwt.GetUserId(User);
        var result = await _investmentService.CreateAsync(userId, request);
        return StatusCode(201, result);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] CreateInvestmentDto request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var userId = _jwt.GetUserId(User);
        var result = await _investmentService.UpdateAsync(userId, id, request);
        return Ok(result);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = _jwt.GetUserId(User);
        await _investmentService.DeleteAsync(userId, id);
        return NoContent();
    }

    [HttpDelete("all")]
    public async Task<IActionResult> DeleteAll()
    {
        var userId = _jwt.GetUserId(User);
        var count = await _investmentService.DeleteAllAsync(userId);
        return Ok(new { deleted = count, message = $"{count} investment record(s) deleted." });
    }

    [HttpPost("refresh-holdings")]
    public async Task<IActionResult> RefreshHoldings()
    {
        var userId = _jwt.GetUserId(User);
        var (fetched, failed) = await _fundHoldings.RefreshUserHoldingsAsync(userId);
        return Ok(new
        {
            fetched,
            failed,
            message = $"Holdings refreshed: {fetched} fund(s) fetched from AMFI, {failed} unavailable."
        });
    }

    [HttpGet("holdings-status")]
    public async Task<IActionResult> HoldingsStatus()
    {
        var userId = _jwt.GetUserId(User);
        var status = await _fundHoldings.GetHoldingsStatusAsync(userId);
        return Ok(status);
    }

    [HttpPost("import-cas")]
    [RequestSizeLimit(10 * 1024 * 1024)] // 10 MB
    public async Task<IActionResult> ImportCas([FromForm] IFormFile file, [FromForm] string? password = null)
    {
        if (file == null || file.Length == 0)
            return BadRequest("Please upload a CAS PDF file.");

        if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Only PDF files are supported.");

        var userId = _jwt.GetUserId(User);
        var cas = await _casParser.ParseAsync(file, password);

        if (cas == null)
            return StatusCode(500, "Failed to parse the CAS PDF.");

        var (added, updated) = await _investmentService.ImportCasAsync(userId, cas);

        // Kick off holdings fetch in the background — doesn't block this response
        var schemeCodes = cas.Folios
            .Select(f => f.SchemeCode)
            .Where(c => c != null)
            .Cast<string>();
        _fundHoldings.EnsureHoldingsInBackground(schemeCodes);

        var total = added + updated;
        var message = added > 0 && updated > 0
            ? $"{added} new fund(s) added, {updated} existing fund(s) updated."
            : added > 0 ? $"{added} fund(s) imported successfully."
            : $"{updated} fund(s) updated with latest values.";
        return Ok(new { imported = total, message });
    }
}
