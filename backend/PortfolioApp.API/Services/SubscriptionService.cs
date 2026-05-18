using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Helpers;
using PortfolioApp.API.Models.DTOs.Subscription;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Services;

public class SubscriptionService
{
    private readonly AppDbContext _db;
    private readonly RazorpayService _razorpay;
    private readonly JwtHelper _jwt;
    private const decimal ProPriceRupees = 199m;

    public SubscriptionService(AppDbContext db, RazorpayService razorpay, JwtHelper jwt)
    {
        _db = db;
        _razorpay = razorpay;
        _jwt = jwt;
    }

    public async Task<SubscriptionStatusDto> GetStatusAsync(int userId)
    {
        var sub = await _db.Subscriptions.FirstOrDefaultAsync(s => s.UserId == userId);
        return new SubscriptionStatusDto
        {
            Plan = sub?.Plan ?? "FREE",
            Status = sub?.Status ?? "NONE",
            StartDate = sub?.StartDate,
            EndDate = sub?.EndDate
        };
    }

    public async Task<CreateOrderResultDto> CreateOrderAsync()
    {
        var order = await _razorpay.CreateOrderAsync(ProPriceRupees);
        return new CreateOrderResultDto
        {
            OrderId = order.Id,
            Amount = order.Amount,
            Currency = order.Currency,
            KeyId = _razorpay.KeyId
        };
    }

    public async Task<VerifyPaymentResultDto> VerifyAndUpgradeAsync(int userId, VerifyPaymentRequestDto request)
    {
        if (!_razorpay.VerifyPaymentSignature(request.RazorpayOrderId, request.RazorpayPaymentId, request.RazorpaySignature))
            throw new UnauthorizedAccessException("Payment signature verification failed.");

        var user = await _db.Users.FindAsync(userId)
            ?? throw new KeyNotFoundException("User not found.");

        user.SubscriptionPlan = "PRO";

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var sub = await _db.Subscriptions.FirstOrDefaultAsync(s => s.UserId == userId);

        if (sub == null)
        {
            sub = new Subscription
            {
                UserId = userId,
                Plan = "PRO",
                Status = "ACTIVE",
                StartDate = today,
                EndDate = today.AddMonths(1)
            };
            _db.Subscriptions.Add(sub);
        }
        else
        {
            // If already PRO, extend by 1 month from today (not from previous end date)
            sub.Plan = "PRO";
            sub.Status = "ACTIVE";
            sub.StartDate = today;
            sub.EndDate = today.AddMonths(1);
        }

        await _db.SaveChangesAsync();

        _db.PaymentTransactions.Add(new PaymentTransaction
        {
            UserId = userId,
            SubscriptionId = sub.Id,
            Amount = ProPriceRupees,
            RazorpayPaymentId = request.RazorpayPaymentId,
            RazorpayOrderId = request.RazorpayOrderId,
            Status = "CAPTURED"
        });
        await _db.SaveChangesAsync();

        var newToken = _jwt.GenerateToken(user.Id, user.Email, "PRO");

        return new VerifyPaymentResultDto
        {
            Token = newToken,
            FullName = user.FullName,
            Email = user.Email,
            SubscriptionPlan = "PRO",
            EndDate = sub.EndDate
        };
    }

    public async Task CancelAsync(int userId)
    {
        var sub = await _db.Subscriptions.FirstOrDefaultAsync(s => s.UserId == userId)
            ?? throw new KeyNotFoundException("No active subscription found.");

        sub.Status = "CANCELLED";
        await _db.SaveChangesAsync();
    }

    public async Task HandleWebhookPaymentCapturedAsync(string paymentId, string orderId)
    {
        // This is a fallback for when the frontend verify call fails but Razorpay confirms payment
        var existing = await _db.PaymentTransactions
            .FirstOrDefaultAsync(t => t.RazorpayPaymentId == paymentId);

        if (existing != null) return; // Already handled by verify endpoint

        // Find transaction by order ID
        var byOrder = await _db.PaymentTransactions
            .FirstOrDefaultAsync(t => t.RazorpayOrderId == orderId);

        if (byOrder != null)
        {
            byOrder.RazorpayPaymentId = paymentId;
            byOrder.Status = "CAPTURED";
            await _db.SaveChangesAsync();
        }
    }

    public async Task HandleWebhookSubscriptionCancelledAsync(int userId)
    {
        var sub = await _db.Subscriptions.FirstOrDefaultAsync(s => s.UserId == userId);
        if (sub == null) return;

        sub.Status = "CANCELLED";
        var user = await _db.Users.FindAsync(userId);
        if (user != null) user.SubscriptionPlan = "FREE";
        await _db.SaveChangesAsync();
    }
}
