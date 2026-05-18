using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PortfolioApp.API.Helpers;
using PortfolioApp.API.Models.DTOs.Subscription;
using PortfolioApp.API.Services;

namespace PortfolioApp.API.Controllers;

[Authorize]
[ApiController]
[Route("api/subscription")]
public class SubscriptionController : ControllerBase
{
    private readonly SubscriptionService _subscriptionService;
    private readonly JwtHelper _jwt;

    public SubscriptionController(SubscriptionService subscriptionService, JwtHelper jwt)
    {
        _subscriptionService = subscriptionService;
        _jwt = jwt;
    }

    [HttpGet("status")]
    public async Task<IActionResult> GetStatus()
    {
        var userId = _jwt.GetUserId(User);
        var status = await _subscriptionService.GetStatusAsync(userId);
        return Ok(status);
    }

    [HttpPost("create-order")]
    public async Task<IActionResult> CreateOrder()
    {
        try
        {
            var order = await _subscriptionService.CreateOrderAsync();
            return Ok(order);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("verify")]
    public async Task<IActionResult> VerifyPayment([FromBody] VerifyPaymentRequestDto request)
    {
        var userId = _jwt.GetUserId(User);
        try
        {
            var result = await _subscriptionService.VerifyAndUpgradeAsync(userId, request);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("cancel")]
    public async Task<IActionResult> Cancel()
    {
        var userId = _jwt.GetUserId(User);
        try
        {
            await _subscriptionService.CancelAsync(userId);
            return Ok(new { message = "Subscription cancelled. Access continues until the end of your billing period." });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
