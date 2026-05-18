namespace PortfolioApp.API.Models.Entities;

public class Subscription
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Plan { get; set; } = "FREE";
    public string Status { get; set; } = "ACTIVE"; // ACTIVE, CANCELLED, EXPIRED
    public string? RazorpaySubscriptionId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    public User User { get; set; } = null!;
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();
}
