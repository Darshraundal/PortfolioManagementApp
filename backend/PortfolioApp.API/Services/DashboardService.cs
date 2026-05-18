using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Models.DTOs.Dashboard;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Services;

public class DashboardService
{
    private readonly AppDbContext _db;
    private readonly MfApiService _mfApi;

    public DashboardService(AppDbContext db, MfApiService mfApi)
    {
        _db = db;
        _mfApi = mfApi;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(int userId)
    {
        var rawRows = await _db.Investments
            .Where(i => i.UserId == userId)
            .ToListAsync();

        if (rawRows.Count == 0)
            return new DashboardSummaryDto();

        // Merge duplicate folios (same ISIN = same fund) before aggregating; skip fully redeemed funds
        var investments = rawRows
            .GroupBy(i => i.Isin ?? $"__noisin_{i.Id}")
            .Select(g => new InvestmentAggregate(
                FundName: g.First().FundName,
                AssetType: g.First().AssetType,
                SchemeCode: g.Select(x => x.SchemeCode).FirstOrDefault(x => x != null),
                AmountInvested: g.Where(x => x.AmountInvested > 0).Sum(x => x.AmountInvested),
                RedemptionAmount: g.Where(x => x.AmountInvested < 0).Sum(x => -x.AmountInvested),
                Quantity: g.Any(x => x.Quantity.HasValue) ? g.Sum(x => x.Quantity ?? 0) : (decimal?)null,
                PurchaseDate: g.Min(x => x.PurchaseDate)
            ))
            // null Quantity = manually added (no unit tracking) = active; 0 = fully redeemed = withdrawn
            .Where(i => i.AmountInvested > 0 && (i.Quantity == null || i.Quantity > 0))
            .ToList();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var totalInvested = investments.Sum(i => i.AmountInvested);

        // Portfolio-level ROI: fetch live NAVs for all MF/ETF holdings with units
        decimal? totalCurrentValue = null;
        decimal? totalGain = null;
        double? totalRoiPct = null;

        var schemeCodes = investments
            .Where(i => i.SchemeCode != null
                     && i.AssetType is "MF" or "ETF"
                     && i.Quantity > 0)
            .Select(i => i.SchemeCode!)
            .Distinct()
            .ToList();

        if (schemeCodes.Count > 0)
        {
            var navMap = await _mfApi.GetCurrentNavBatchAsync(schemeCodes);
            decimal currentSum = 0;
            decimal costWithNav = 0;

            foreach (var inv in investments)
            {
                if (inv.SchemeCode != null
                    && navMap.TryGetValue(inv.SchemeCode, out var nav)
                    && inv.Quantity > 0)
                {
                    currentSum += nav * inv.Quantity!.Value;
                    costWithNav += inv.AmountInvested;
                }
            }

            if (costWithNav > 0)
            {
                // Include non-NAV investments at cost so: currentValue = invested + gain always holds
                totalCurrentValue = currentSum + (totalInvested - costWithNav);
                totalGain = currentSum - costWithNav;
                totalRoiPct = Math.Round((double)(totalGain.Value / costWithNav * 100), 2);
            }
        }

        var (stockConcentration, sectorAllocation) = await BuildHoldingsBreakdownAsync(investments, totalInvested);

        var summary = new DashboardSummaryDto
        {
            TotalInvested = totalInvested,
            TotalFunds = investments.Count,
            LargestInvestment = investments.Max(i => i.AmountInvested),
            // Use raw rows for time-based metrics so each transaction's actual date is respected
            ThisMonthInvested = rawRows
                .Where(i => i.AmountInvested > 0
                         && i.PurchaseDate.Year == today.Year
                         && i.PurchaseDate.Month == today.Month)
                .Sum(i => i.AmountInvested),
            TotalCurrentValue = totalCurrentValue,
            TotalGain = totalGain,
            TotalRoiPct = totalRoiPct,
            AllocationByType = BuildAllocation(investments, totalInvested),
            MonthlyTrend = BuildMonthlyTrend(rawRows),
            StockConcentration = stockConcentration,
            SectorAllocation = sectorAllocation
        };

        return summary;
    }

    private record InvestmentAggregate(
        string FundName, string AssetType, string? SchemeCode,
        decimal AmountInvested, decimal RedemptionAmount, decimal? Quantity, DateOnly PurchaseDate);

    private static List<AllocationItemDto> BuildAllocation(
        List<InvestmentAggregate> investments, decimal totalInvested)
    {
        return investments
            .GroupBy(i => i.AssetType)
            .Select(g => new AllocationItemDto
            {
                Type = g.Key,
                Amount = g.Sum(i => i.AmountInvested),
                Percentage = totalInvested > 0
                    ? Math.Round((double)(g.Sum(i => i.AmountInvested) / totalInvested) * 100, 1)
                    : 0
            })
            .OrderByDescending(a => a.Amount)
            .ToList();
    }

    private async Task<(List<StockConcentrationItemDto> Stocks, List<SectorAllocationItemDto> Sectors)>
        BuildHoldingsBreakdownAsync(List<InvestmentAggregate> investments, decimal totalInvested)
    {
        var empty = (new List<StockConcentrationItemDto>(), new List<SectorAllocationItemDto>());
        if (totalInvested == 0) return empty;

        var schemeCodes = investments
            .Where(i => i.SchemeCode != null)
            .Select(i => i.SchemeCode!)
            .Distinct()
            .ToList();

        if (schemeCodes.Count == 0) return empty;

        var holdings = await _db.FundHoldings
            .Where(h => schemeCodes.Contains(h.SchemeCode))
            .ToListAsync();

        if (holdings.Count == 0) return empty;

        // Weight of each fund in the user's total portfolio (as a fraction 0–1)
        var fundWeights = investments
            .Where(i => i.SchemeCode != null)
            .ToDictionary(i => i.SchemeCode!, i => (double)(i.AmountInvested / totalInvested));

        var stockAccum = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var sectorAccum = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        foreach (var h in holdings)
        {
            if (!fundWeights.TryGetValue(h.SchemeCode, out var weight)) continue;
            var contrib = (double)h.Percentage * weight;

            stockAccum[h.StockName] = stockAccum.GetValueOrDefault(h.StockName) + contrib;

            if (!string.IsNullOrWhiteSpace(h.Sector))
                sectorAccum[h.Sector] = sectorAccum.GetValueOrDefault(h.Sector) + contrib;
        }

        var sorted = stockAccum.OrderByDescending(kv => kv.Value).ToList();
        var stockItems = sorted.Take(7).Select(kv => new StockConcentrationItemDto
        {
            StockName = kv.Key,
            Percentage = Math.Round(kv.Value, 2)
        }).ToList();

        var othersSum = sorted.Skip(7).Sum(kv => kv.Value);
        if (othersSum > 0.01)
            stockItems.Add(new StockConcentrationItemDto { StockName = "Other stocks", Percentage = Math.Round(othersSum, 2) });

        var sectorItems = sectorAccum
            .OrderByDescending(kv => kv.Value)
            .Select(kv => new SectorAllocationItemDto
            {
                Sector = kv.Key,
                Percentage = Math.Round(kv.Value, 2)
            })
            .ToList();

        return (stockItems, sectorItems);
    }

    public async Task<List<FundMonthlyBreakdownDto>> GetFundMonthlyBreakdownAsync(int userId)
    {
        var rawRows = await _db.Investments
            .Where(i => i.UserId == userId && i.AmountInvested > 0)
            .ToListAsync();

        return rawRows
            .GroupBy(i => new
            {
                Fund = i.Isin ?? i.FundName,
                i.FundName,
                Month = new DateOnly(i.PurchaseDate.Year, i.PurchaseDate.Month, 1)
            })
            .Select(g => new FundMonthlyBreakdownDto
            {
                FundName = g.First().FundName,
                Month    = g.Key.Month.ToString("MMM yyyy"),
                Amount   = g.Sum(x => x.AmountInvested)
            })
            .OrderBy(x => x.Month)
            .ThenBy(x => x.FundName)
            .ToList();
    }

    private static List<MonthlyTrendItemDto> BuildMonthlyTrend(List<Investment> rawRows)
    {
        var result = new List<MonthlyTrendItemDto>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        for (int monthsBack = 11; monthsBack >= 0; monthsBack--)
        {
            var date = today.AddMonths(-monthsBack);
            var amount = rawRows
                .Where(i => i.AmountInvested > 0
                         && i.PurchaseDate.Year == date.Year
                         && i.PurchaseDate.Month == date.Month)
                .Sum(i => i.AmountInvested);

            result.Add(new MonthlyTrendItemDto
            {
                Month = date.ToString("MMM yyyy"),
                Amount = amount
            });
        }

        return result;
    }
}
