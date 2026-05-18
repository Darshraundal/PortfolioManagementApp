namespace PortfolioApp.API.Models.DTOs.AiInsight;

public class GenerateInsightRequestDto
{
    public string InsightType { get; set; } = string.Empty;
}

public class AiInsightResultDto
{
    public string InsightType { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
    public int UsageUsed { get; set; }
    public int UsageLimit { get; set; }
}

public class AiUsageDto
{
    public int Used { get; set; }
    public int Limit { get; set; }
}
