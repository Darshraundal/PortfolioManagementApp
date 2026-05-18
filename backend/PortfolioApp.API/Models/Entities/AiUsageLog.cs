namespace PortfolioApp.API.Models.Entities;

public class AiUsageLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string YearMonth { get; set; } = string.Empty; // e.g. "2026-05"
    public int RequestCount { get; set; } = 0;

    public User User { get; set; } = null!;
}
