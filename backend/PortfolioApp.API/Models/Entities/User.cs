namespace PortfolioApp.API.Models.Entities;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string SubscriptionPlan { get; set; } = "FREE"; // FREE or PRO
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Investment> Investments { get; set; } = new List<Investment>();
    public ICollection<AiUsageLog> AiUsageLogs { get; set; } = new List<AiUsageLog>();
    public Subscription? Subscription { get; set; }
}
