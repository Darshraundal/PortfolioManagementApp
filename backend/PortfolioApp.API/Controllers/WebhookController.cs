using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PortfolioApp.API.Services;

namespace PortfolioApp.API.Controllers;

[ApiController]
[Route("api/webhook")]
public class WebhookController : ControllerBase
{
    private readonly RazorpayService _razorpay;
    private readonly SubscriptionService _subscriptionService;
    private readonly ILogger<WebhookController> _logger;

    public WebhookController(
        RazorpayService razorpay,
        SubscriptionService subscriptionService,
        ILogger<WebhookController> logger)
    {
        _razorpay = razorpay;
        _subscriptionService = subscriptionService;
        _logger = logger;
    }

    [HttpPost("razorpay")]
    public async Task<IActionResult> RazorpayWebhook()
    {
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        Request.Body.Position = 0;

        var signature = Request.Headers["X-Razorpay-Signature"].ToString();

        if (!_razorpay.VerifyWebhookSignature(body, signature))
        {
            _logger.LogWarning("Razorpay webhook signature verification failed.");
            return Unauthorized();
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var eventType = doc.RootElement.GetProperty("event").GetString();
            _logger.LogInformation("Razorpay webhook received: {Event}", eventType);

            switch (eventType)
            {
                case "payment.captured":
                    await HandlePaymentCaptured(doc.RootElement);
                    break;
                case "subscription.cancelled":
                    await HandleSubscriptionCancelled(doc.RootElement);
                    break;
                default:
                    _logger.LogInformation("Unhandled webhook event: {Event}", eventType);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing Razorpay webhook.");
            return StatusCode(500);
        }

        return Ok();
    }

    private async Task HandlePaymentCaptured(JsonElement root)
    {
        var payload = root.GetProperty("payload").GetProperty("payment").GetProperty("entity");
        var paymentId = payload.GetProperty("id").GetString() ?? string.Empty;
        var orderId = payload.GetProperty("order_id").GetString() ?? string.Empty;

        await _subscriptionService.HandleWebhookPaymentCapturedAsync(paymentId, orderId);
    }

    private async Task HandleSubscriptionCancelled(JsonElement root)
    {
        var payload = root.GetProperty("payload").GetProperty("subscription").GetProperty("entity");
        // notes.userId is set when creating the subscription (for future Razorpay Subscriptions support)
        if (payload.TryGetProperty("notes", out var notes) &&
            notes.TryGetProperty("userId", out var userIdEl) &&
            int.TryParse(userIdEl.GetString(), out var userId))
        {
            await _subscriptionService.HandleWebhookSubscriptionCancelledAsync(userId);
        }
    }
}
