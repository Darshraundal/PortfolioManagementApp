using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Models.DTOs.AiInsight;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Services;

public class AiInsightService
{
    private readonly AppDbContext _db;
    private readonly GeminiService _gemini;
    private const int ProMonthlyLimit = 50;

    public AiInsightService(AppDbContext db, GeminiService gemini)
    {
        _db = db;
        _gemini = gemini;
    }

    public async Task<AiUsageDto> GetUsageAsync(int userId)
    {
        var yearMonth = DateTime.UtcNow.ToString("yyyy-MM");
        var log = await _db.AiUsageLogs
            .FirstOrDefaultAsync(a => a.UserId == userId && a.YearMonth == yearMonth);

        return new AiUsageDto { Used = log?.RequestCount ?? 0, Limit = ProMonthlyLimit };
    }

    public async Task<AiInsightResultDto> GenerateAsync(int userId, string insightType)
    {
        var user = await _db.Users.FindAsync(userId)
            ?? throw new KeyNotFoundException("User not found.");

        if (user.SubscriptionPlan != "PRO")
            throw new UnauthorizedAccessException("PRO subscription required for AI Insights.");

        var yearMonth = DateTime.UtcNow.ToString("yyyy-MM");
        var log = await _db.AiUsageLogs
            .FirstOrDefaultAsync(a => a.UserId == userId && a.YearMonth == yearMonth);

        if ((log?.RequestCount ?? 0) >= ProMonthlyLimit)
            throw new InvalidOperationException($"Monthly limit of {ProMonthlyLimit} insights reached.");

        var investments = await _db.Investments
            .Where(i => i.UserId == userId)
            .ToListAsync();

        if (investments.Count == 0)
            throw new InvalidOperationException("Add investments first to generate insights.");

        var prompt = BuildPrompt(investments, insightType);
        var text = await _gemini.GenerateInsightAsync(prompt);

        if (log == null)
        {
            log = new AiUsageLog { UserId = userId, YearMonth = yearMonth, RequestCount = 1 };
            _db.AiUsageLogs.Add(log);
        }
        else
        {
            log.RequestCount++;
        }
        await _db.SaveChangesAsync();

        return new AiInsightResultDto
        {
            InsightType = insightType,
            Text = text,
            GeneratedAt = DateTime.UtcNow,
            UsageUsed = log.RequestCount,
            UsageLimit = ProMonthlyLimit
        };
    }

    private static string BuildPrompt(List<Investment> investments, string insightType)
    {
        var total = investments.Sum(i => i.AmountInvested);
        var byType = investments
            .GroupBy(i => i.AssetType)
            .Select(g => $"{g.Key}: ₹{g.Sum(i => i.AmountInvested):N0} ({g.Count()} holding{(g.Count() == 1 ? "" : "s")})")
            .ToList();
        var topFunds = investments
            .OrderByDescending(i => i.AmountInvested)
            .Take(5)
            .Select(i => $"  - {i.FundName} ({i.AssetType}): ₹{i.AmountInvested:N0}")
            .ToList();

        var context = $"""
            Portfolio data:
            Total invested: ₹{total:N0}
            Number of holdings: {investments.Count}
            Breakdown by type: {string.Join(", ", byType)}
            Top 5 holdings by amount:
            {string.Join("\n", topFunds)}
            """;

        return insightType switch
        {
            "portfolio_summary" =>
                $"{context}\n\nWrite a concise summary of this portfolio's composition, balance across asset types, and any notable patterns.",
            "diversification_tip" =>
                $"{context}\n\nAnalyze the diversification across asset types and number of holdings. Identify concentration risks and comment on whether the portfolio appears well-spread.",
            "overlap_commentary" =>
                $"{context}\n\nComment on the mutual fund holdings. Note which fund categories are represented and any potential stock overlap risks based on the fund names.",
            _ =>
                $"{context}\n\nProvide a general observation about this investment portfolio."
        };
    }
}
