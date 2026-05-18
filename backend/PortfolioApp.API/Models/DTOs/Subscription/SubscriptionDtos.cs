namespace PortfolioApp.API.Models.DTOs.Subscription;

public class SubscriptionStatusDto
{
    public string Plan { get; set; } = "FREE";
    public string Status { get; set; } = "NONE";
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public class CreateOrderResultDto
{
    public string OrderId { get; set; } = string.Empty;
    public int Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public string KeyId { get; set; } = string.Empty;
}

public class VerifyPaymentRequestDto
{
    public string RazorpayPaymentId { get; set; } = string.Empty;
    public string RazorpayOrderId { get; set; } = string.Empty;
    public string RazorpaySignature { get; set; } = string.Empty;
}

public class VerifyPaymentResultDto
{
    public string Token { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SubscriptionPlan { get; set; } = "PRO";
    public DateOnly? EndDate { get; set; }
}
