using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Models.Entities;
using System.Globalization;

namespace PortfolioApp.API.Services;

/// <summary>
/// Fetches and caches mutual fund portfolio holdings from AMFI.
/// Registered as a singleton so it can run background tasks that outlive individual HTTP requests.
/// </summary>
public class FundHoldingsService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<FundHoldingsService> _logger;

    // Re-fetch holdings older than 45 days (AMFI publishes monthly)
    private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(45);

    public FundHoldingsService(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpFactory,
        ILogger<FundHoldingsService> logger)
    {
        _scopeFactory = scopeFactory;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    // ── Called after CAS import — non-blocking, runs in background ────────────
    public void EnsureHoldingsInBackground(IEnumerable<string> schemeCodes)
    {
        var codes = schemeCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList();
        if (codes.Count == 0) return;

        _ = Task.Run(async () =>
        {
            try { await EnsureHoldingsAsync(codes); }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background holdings fetch failed.");
            }
        });
    }

    // ── Check staleness, fetch only what's missing / expired ─────────────────
    public async Task EnsureHoldingsAsync(IEnumerable<string> schemeCodes)
    {
        var codes = schemeCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList();
        if (codes.Count == 0) return;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var staleDate = DateOnly.FromDateTime(DateTime.UtcNow.Subtract(StaleAfter));

        var freshCodes = await db.FundHoldings
            .Where(h => codes.Contains(h.SchemeCode) && h.AsOfDate >= staleDate)
            .Select(h => h.SchemeCode)
            .Distinct()
            .ToListAsync();

        var toFetch = codes.Except(freshCodes).ToList();
        if (toFetch.Count == 0)
        {
            _logger.LogDebug("All {Count} scheme(s) already have fresh holdings.", codes.Count);
            return;
        }

        _logger.LogInformation("Fetching AMFI holdings for {Count} scheme(s): {Codes}",
            toFetch.Count, string.Join(", ", toFetch));

        foreach (var code in toFetch)
        {
            try { await FetchAndSaveAsync(code, db); }
            catch (Exception ex)
            {
                _logger.LogWarning("Holdings fetch failed for scheme {Code}: {Message}", code, ex.Message);
            }
        }
    }

    // ── Force-refresh all holdings for a user (ignores staleness) ────────────
    public async Task<(int Fetched, int Failed)> RefreshUserHoldingsAsync(int userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var codes = await db.Investments
            .Where(i => i.UserId == userId && i.SchemeCode != null && i.AmountInvested > 0)
            .Select(i => i.SchemeCode!)
            .Distinct()
            .ToListAsync();

        if (codes.Count == 0) return (0, 0);

        // Wipe existing data so fresh fetch replaces it
        var old = db.FundHoldings.Where(h => codes.Contains(h.SchemeCode));
        db.FundHoldings.RemoveRange(old);
        await db.SaveChangesAsync();

        int fetched = 0, failed = 0;
        foreach (var code in codes)
        {
            try { await FetchAndSaveAsync(code, db); fetched++; }
            catch (Exception ex)
            {
                _logger.LogWarning("Force-refresh failed for {Code}: {Message}", code, ex.Message);
                failed++;
            }
        }

        _logger.LogInformation("Holdings refresh complete — {Fetched} fetched, {Failed} failed.", fetched, failed);
        return (fetched, failed);
    }

    // ── Holdings status for a user ────────────────────────────────────────────
    public async Task<List<HoldingsStatusItem>> GetHoldingsStatusAsync(int userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var userSchemes = await db.Investments
            .Where(i => i.UserId == userId && i.SchemeCode != null && i.AmountInvested > 0)
            .GroupBy(i => new { i.SchemeCode, i.FundName })
            .Select(g => new { g.Key.SchemeCode, g.Key.FundName })
            .ToListAsync();

        var holdingsByScheme = await db.FundHoldings
            .Where(h => userSchemes.Select(s => s.SchemeCode!).Contains(h.SchemeCode))
            .GroupBy(h => h.SchemeCode)
            .Select(g => new { SchemeCode = g.Key, Count = g.Count(), AsOfDate = g.Max(h => h.AsOfDate) })
            .ToListAsync();

        var statusMap = holdingsByScheme.ToDictionary(h => h.SchemeCode);

        return userSchemes.Select(s => new HoldingsStatusItem
        {
            SchemeCode = s.SchemeCode!,
            FundName = s.FundName,
            HasHoldings = statusMap.ContainsKey(s.SchemeCode!),
            StockCount = statusMap.TryGetValue(s.SchemeCode!, out var h) ? h.Count : 0,
            AsOfDate = statusMap.TryGetValue(s.SchemeCode!, out var h2) ? h2.AsOfDate.ToString("MMM yyyy") : null,
            IsStale = statusMap.TryGetValue(s.SchemeCode!, out var h3)
                      && h3.AsOfDate < DateOnly.FromDateTime(DateTime.UtcNow.Subtract(StaleAfter))
        }).OrderBy(s => s.FundName).ToList();
    }

    // ─────────────────────────────────────────────────────────────────────────

    private async Task FetchAndSaveAsync(string schemeCode, AppDbContext db)
    {
        var holdings = await FetchFromAmfiAsync(schemeCode);
        if (holdings.Count == 0)
        {
            _logger.LogInformation("No AMFI data found for scheme {SchemeCode}.", schemeCode);
            return;
        }

        var existing = db.FundHoldings.Where(h => h.SchemeCode == schemeCode);
        db.FundHoldings.RemoveRange(existing);
        db.FundHoldings.AddRange(holdings);
        await db.SaveChangesAsync();

        _logger.LogInformation("Saved {Count} holdings for scheme {SchemeCode}.", holdings.Count, schemeCode);
    }

    private async Task<List<FundHolding>> FetchFromAmfiAsync(string schemeCode)
    {
        using var http = _httpFactory.CreateClient();
        http.Timeout = TimeSpan.FromSeconds(25);

        // Try current month first, then fall back up to 2 previous months
        // (AMFI typically publishes the previous month's data by the 10th of next month)
        for (int monthsBack = 0; monthsBack < 3; monthsBack++)
        {
            var date = DateTime.UtcNow.AddMonths(-monthsBack);
            var ym = $"{date.Year}{date.Month:D2}";

            try
            {
                var url = $"https://portal.amfiindia.com/DownloadData.aspx?mf=0&dt={ym}&fn=portfolio&ftype=Holding";
                using var response = await http.GetAsync(url);

                if (!response.IsSuccessStatusCode) continue;

                var content = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrWhiteSpace(content)) continue;

                var asOfDate = new DateOnly(date.Year, date.Month, 1);
                var holdings = ParseAmfiPortfolio(content, schemeCode, asOfDate);

                if (holdings.Count > 0)
                {
                    _logger.LogInformation("AMFI: parsed {Count} holdings for {Code} from {YM}.",
                        holdings.Count, schemeCode, ym);
                    return holdings;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug("AMFI attempt (monthsBack={M}) for {Code}: {Msg}", monthsBack, schemeCode, ex.Message);
            }
        }

        return new List<FundHolding>();
    }

    /// <summary>
    /// Parses AMFI's semicolon-delimited monthly portfolio text file.
    /// Finds the section for <paramref name="schemeCode"/> and extracts stock name, %, and sector.
    /// </summary>
    private static List<FundHolding> ParseAmfiPortfolio(string content, string schemeCode, DateOnly asOfDate)
    {
        var result = new List<FundHolding>();
        var lines = content.Split('\n');
        bool inScheme = false;
        bool pastHeader = false;
        string? currentSector = null;

        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd('\r').Trim();

            if (string.IsNullOrWhiteSpace(line))
            {
                // Blank line after we've started collecting = end of this scheme's block
                if (inScheme && result.Count > 0) break;
                continue;
            }

            // Locate the header row for our target scheme
            if (!inScheme)
            {
                if (line.Contains(schemeCode, StringComparison.Ordinal))
                {
                    inScheme = true;
                    pastHeader = false;
                }
                continue;
            }

            // Skip column-header row (e.g. "Issuer Name;ISIN;% to Net Assets")
            if (!pastHeader)
            {
                var lower = line.ToLowerInvariant();
                if (lower.Contains("issuer name") || lower.Contains("company name") ||
                    lower.Contains("instrument") || lower.Contains("% to"))
                {
                    pastHeader = true;
                }
                continue;
            }

            // End sentinel
            if (line.StartsWith("Total", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Grand Total", StringComparison.OrdinalIgnoreCase))
                break;

            var parts = line.Split(';');
            if (parts.Length < 2) continue;

            // Find a valid percentage in the trailing columns
            decimal pct = 0;
            bool foundPct = false;
            for (int i = parts.Length - 1; i >= Math.Max(0, parts.Length - 4); i--)
            {
                var candidate = parts[i].Trim().TrimEnd('%');
                if (decimal.TryParse(candidate, NumberStyles.Any, CultureInfo.InvariantCulture, out pct)
                    && pct > 0 && pct < 100)
                {
                    foundPct = true;
                    break;
                }
            }

            if (!foundPct) continue;

            var stockName = parts[0].Trim();
            if (string.IsNullOrWhiteSpace(stockName)) continue;

            // Try to extract sector from intermediate columns
            for (int i = Math.Max(1, parts.Length - 4); i < parts.Length - 1; i++)
            {
                var candidate = parts[i].Trim();
                if (!string.IsNullOrWhiteSpace(candidate)
                    && candidate.Length > 2
                    && !decimal.TryParse(candidate.TrimEnd('%'), NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                {
                    currentSector = candidate;
                    break;
                }
            }

            result.Add(new FundHolding
            {
                SchemeCode = schemeCode,
                StockName = stockName,
                Percentage = pct,
                Sector = currentSector,
                AsOfDate = asOfDate
            });
        }

        return result;
    }
}

public class HoldingsStatusItem
{
    public string SchemeCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public bool HasHoldings { get; set; }
    public int StockCount { get; set; }
    public string? AsOfDate { get; set; }
    public bool IsStale { get; set; }
}
