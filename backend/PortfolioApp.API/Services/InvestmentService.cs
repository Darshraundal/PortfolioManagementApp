using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Models.DTOs.Investment;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Services;

public class InvestmentService
{
    private readonly AppDbContext _db;
    private readonly MfApiService _mfApi;

    public InvestmentService(AppDbContext db, MfApiService mfApi)
    {
        _db = db;
        _mfApi = mfApi;
    }

    public async Task<List<InvestmentDto>> GetAllAsync(int userId)
    {
        var rows = await _db.Investments
            .Where(i => i.UserId == userId)
            .ToListAsync();

        // Merge rows with the same ISIN into one entry (multiple folios of same fund)
        var investments = rows
            .GroupBy(i => i.Isin ?? $"__noisin_{i.Id}")
            .Select(g =>
            {
                var first = g.OrderBy(x => x.PurchaseDate).First();
                return new InvestmentDto
                {
                    Id = first.Id,
                    AssetType = first.AssetType,
                    FundName = first.FundName,
                    Isin = first.Isin,
                    SchemeCode = g.Select(x => x.SchemeCode).FirstOrDefault(x => x != null),
                    AmountInvested = g.Where(x => x.AmountInvested > 0).Sum(x => x.AmountInvested),
                    RedemptionProceeds = g.Where(x => x.AmountInvested < 0).Sum(x => -x.AmountInvested),
                    Quantity = g.Any(x => x.Quantity.HasValue) ? g.Sum(x => x.Quantity ?? 0) : (decimal?)null,
                    PurchaseDate = first.PurchaseDate,
                    WithdrawalDate = g.Where(x => x.AmountInvested < 0)
                                      .Select(x => (DateOnly?)x.PurchaseDate)
                                      .OrderByDescending(x => x)
                                      .FirstOrDefault()
                                   ?? g.Select(x => x.WithdrawalDate).FirstOrDefault(x => x.HasValue),
                    Notes = first.Notes,
                    CreatedAt = first.CreatedAt
                };
            })
            .Where(i => i.AmountInvested > 0)
            .OrderByDescending(i => i.AmountInvested)
            .ToList();

        // Fetch live NAV for MF/ETF holdings that have a scheme code and units
        var schemeCodes = investments
            .Where(i => i.SchemeCode != null
                     && i.AssetType is "MF" or "ETF"
                     && (i.Quantity ?? 0) > 0)
            .Select(i => i.SchemeCode!)
            .Distinct()
            .ToList();

        if (schemeCodes.Count > 0)
        {
            var navMap = await _mfApi.GetCurrentNavBatchAsync(schemeCodes);
            foreach (var inv in investments)
            {
                if (inv.SchemeCode != null
                    && navMap.TryGetValue(inv.SchemeCode, out var nav)
                    && (inv.Quantity ?? 0) > 0)
                {
                    inv.CurrentNav = nav;
                    inv.CurrentValue = nav * inv.Quantity!.Value;
                    inv.Gain = inv.CurrentValue - inv.AmountInvested;
                    inv.RoiPct = inv.AmountInvested > 0
                        ? Math.Round((double)(inv.Gain!.Value / inv.AmountInvested * 100), 2)
                        : null;
                }
            }
        }

        return investments;
    }

    public async Task<InvestmentDto> CreateAsync(int userId, CreateInvestmentDto request)
    {
        if (!IsValidAssetType(request.AssetType))
            throw new ArgumentException("Asset type must be STOCK, MF, or ETF.");

        var investment = new Investment
        {
            UserId = userId,
            AssetType = request.AssetType.ToUpper(),
            FundName = request.FundName.Trim(),
            Isin = request.Isin?.Trim().ToUpper(),
            SchemeCode = request.SchemeCode?.Trim(),
            AmountInvested = request.AmountInvested,
            Quantity = request.Quantity,
            PurchaseDate = request.PurchaseDate,
            WithdrawalDate = request.WithdrawalDate,
            Notes = request.Notes?.Trim()
        };

        _db.Investments.Add(investment);
        await _db.SaveChangesAsync();
        return ToDto(investment);
    }

    public async Task<InvestmentDto> UpdateAsync(int userId, int investmentId, CreateInvestmentDto request)
    {
        var investment = await GetUserInvestmentOrThrowAsync(userId, investmentId);

        if (!IsValidAssetType(request.AssetType))
            throw new ArgumentException("Asset type must be STOCK, MF, or ETF.");

        investment.AssetType = request.AssetType.ToUpper();
        investment.FundName = request.FundName.Trim();
        investment.Isin = request.Isin?.Trim().ToUpper();
        investment.SchemeCode = request.SchemeCode?.Trim();
        investment.AmountInvested = request.AmountInvested;
        investment.Quantity = request.Quantity;
        investment.PurchaseDate = request.PurchaseDate;
        investment.WithdrawalDate = request.WithdrawalDate;
        investment.Notes = request.Notes?.Trim();
        investment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return ToDto(investment);
    }

    public async Task DeleteAsync(int userId, int investmentId)
    {
        var investment = await GetUserInvestmentOrThrowAsync(userId, investmentId);
        _db.Investments.Remove(investment);
        await _db.SaveChangesAsync();
    }

    public async Task<int> DeleteAllAsync(int userId)
    {
        var all = await _db.Investments.Where(i => i.UserId == userId).ToListAsync();
        _db.Investments.RemoveRange(all);
        await _db.SaveChangesAsync();
        return all.Count;
    }

    public async Task<(int Added, int Updated)> ImportCasAsync(int userId, CasParseResult cas)
    {
        // Merge same-ISIN folios in the incoming batch and collect all purchase transactions
        var incoming = cas.Folios
            .Where(f => f.Isin != null)
            .GroupBy(f => f.Isin!.ToUpper())
            .Select(g =>
            {
                var transactions = g
                    .SelectMany(f => f.Transactions)
                    .Select(t => new
                    {
                        Date = DateOnly.TryParse(t.Date, out var d) ? d : (DateOnly?)null,
                        t.Amount
                    })
                    .Where(t => t.Date.HasValue && t.Amount != 0)  // allow negatives (redemptions)
                    .Select(t => (Date: t.Date!.Value, t.Amount))
                    .OrderBy(t => t.Date)
                    .ToList();

                var fallbackDate = g
                    .Select(x => DateOnly.TryParse(x.PurchaseDate, out var d) ? d : (DateOnly?)null)
                    .Where(d => d.HasValue).Select(d => d!.Value)
                    .DefaultIfEmpty(DateOnly.FromDateTime(DateTime.Today))
                    .Min();

                return new
                {
                    Isin = g.Key,
                    SchemeName = g.First().SchemeName.Trim(),
                    SchemeCode = g.Select(x => x.SchemeCode).FirstOrDefault(x => x != null),
                    TotalUnits = g.Sum(x => (decimal)x.Units),
                    FallbackValue = g.Sum(x => (decimal)x.Value),
                    FallbackDate = fallbackDate,
                    Transactions = transactions
                };
            })
            .ToList();

        // Delete all existing rows for ISINs in this import (full refresh per fund)
        var incomingIsins = incoming.Select(f => f.Isin).ToHashSet();
        var toDelete = await _db.Investments
            .Where(i => i.UserId == userId && i.Isin != null && incomingIsins.Contains(i.Isin))
            .ToListAsync();

        _db.Investments.RemoveRange(toDelete);
        int updated = toDelete.Select(r => r.Isin).Distinct().Count();
        int added = 0;

        foreach (var folio in incoming)
        {
            if (folio.Transactions.Count > 0)
            {
                // One row per transaction; redemptions have negative AmountInvested.
                // TotalUnits (closing balance, already net of redemptions) goes on the
                // first purchase row so GetAllAsync sums units correctly.
                bool unitsAssigned = false;
                foreach (var txn in folio.Transactions)
                {
                    bool assignUnits = !unitsAssigned && txn.Amount > 0;
                    _db.Investments.Add(new Investment
                    {
                        UserId = userId,
                        AssetType = "MF",
                        FundName = folio.SchemeName,
                        Isin = folio.Isin,
                        SchemeCode = folio.SchemeCode,
                        AmountInvested = txn.Amount,
                        Quantity = assignUnits ? folio.TotalUnits : 0,
                        PurchaseDate = txn.Date
                    });
                    if (assignUnits) unitsAssigned = true;
                }
            }
            else
            {
                // No transaction history available — fall back to folio summary
                _db.Investments.Add(new Investment
                {
                    UserId = userId,
                    AssetType = "MF",
                    FundName = folio.SchemeName,
                    Isin = folio.Isin,
                    SchemeCode = folio.SchemeCode,
                    AmountInvested = folio.FallbackValue,
                    Quantity = folio.TotalUnits,
                    PurchaseDate = folio.FallbackDate
                });
            }
            added++;
        }

        await _db.SaveChangesAsync();
        return (added, updated);
    }

    private async Task<Investment> GetUserInvestmentOrThrowAsync(int userId, int investmentId)
    {
        var investment = await _db.Investments
            .FirstOrDefaultAsync(i => i.Id == investmentId && i.UserId == userId);

        if (investment == null)
            throw new KeyNotFoundException("Investment not found.");

        return investment;
    }

    private static bool IsValidAssetType(string type) =>
        type.ToUpper() is "STOCK" or "MF" or "ETF";

    private static InvestmentDto ToDto(Investment i) => new()
    {
        Id = i.Id,
        AssetType = i.AssetType,
        FundName = i.FundName,
        Isin = i.Isin,
        SchemeCode = i.SchemeCode,
        AmountInvested = i.AmountInvested,
        RedemptionProceeds = 0,
        Quantity = i.Quantity,
        PurchaseDate = i.PurchaseDate,
        WithdrawalDate = i.WithdrawalDate,
        Notes = i.Notes,
        CreatedAt = i.CreatedAt
    };
}
