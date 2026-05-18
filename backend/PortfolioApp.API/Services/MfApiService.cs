using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Models.DTOs.MfScheme;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Services;

public class MfApiService
{
    private readonly HttpClient _http;
    private readonly AppDbContext _db;
    private readonly ILogger<MfApiService> _logger;
    private const string BaseUrl = "https://api.mfapi.in/mf";

    // Once the local DB has this many schemes we skip the live API for searches
    private const int LocalSearchThreshold = 500;

    public MfApiService(HttpClient http, AppDbContext db, ILogger<MfApiService> logger)
    {
        _http = http;
        _db = db;
        _logger = logger;
    }

    // ── Search ─────────────────────────────────────────────────────────────
    public async Task<List<MfSchemeDto>> SearchSchemesAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
            return new List<MfSchemeDto>();

        // If local DB is already populated, always search there — instant & offline
        var localCount = await _db.MutualFundSchemes.CountAsync();
        if (localCount >= LocalSearchThreshold)
            return await SearchFromCacheAsync(query);

        // Otherwise hit mfapi.in and fall back to cache on failure
        try
        {
            var response = await _http.GetAsync($"{BaseUrl}/search?q={Uri.EscapeDataString(query)}");
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var results = JsonSerializer.Deserialize<List<MfApiSearchResult>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return results?.Select(r => new MfSchemeDto
            {
                SchemeCode = r.SchemeCode.ToString(),
                SchemeName = r.SchemeName,
                FundHouse  = ExtractFundHouse(r.SchemeName)
            }).Take(15).ToList() ?? new List<MfSchemeDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning("mfapi.in search failed for '{Query}': {Message}", query, ex.Message);
            return await SearchFromCacheAsync(query);
        }
    }

    // ── Scheme status (how many are in local DB) ───────────────────────────
    public async Task<(int Count, bool IsFullyLoaded)> GetStatusAsync()
    {
        var count = await _db.MutualFundSchemes.CountAsync();
        return (count, count >= LocalSearchThreshold);
    }

    // ── Bulk import all schemes from mfapi.in ──────────────────────────────
    public async Task<int> ImportAllSchemesAsync()
    {
        _logger.LogInformation("Starting bulk MF scheme import from mfapi.in...");

        _http.Timeout = TimeSpan.FromMinutes(3); // this call downloads ~1 MB

        var response = await _http.GetAsync(BaseUrl);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        var allSchemes = JsonSerializer.Deserialize<List<MfApiSearchResult>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (allSchemes == null || allSchemes.Count == 0)
            return 0;

        // Get scheme codes that already exist to avoid duplicates
        var existingCodes = await _db.MutualFundSchemes
            .Select(s => s.SchemeCode)
            .ToHashSetAsync();

        var toAdd = allSchemes
            .Where(s => !existingCodes.Contains(s.SchemeCode.ToString()))
            .Select(s => new MutualFundScheme
            {
                SchemeCode = s.SchemeCode.ToString(),
                SchemeName = s.SchemeName,
                FundHouse  = ExtractFundHouse(s.SchemeName),
                UpdatedAt  = DateTime.UtcNow
            })
            .ToList();

        // Insert in batches of 500 to stay memory-efficient
        const int batchSize = 500;
        for (int i = 0; i < toAdd.Count; i += batchSize)
        {
            _db.MutualFundSchemes.AddRange(toAdd.Skip(i).Take(batchSize));
            await _db.SaveChangesAsync();
        }

        _logger.LogInformation("Imported {Count} MF schemes into local DB.", toAdd.Count);
        return toAdd.Count;
    }

    // ── Scheme detail ──────────────────────────────────────────────────────
    public async Task<MfSchemeDto?> GetSchemeDetailAsync(string schemeCode)
    {
        try
        {
            var response = await _http.GetAsync($"{BaseUrl}/{schemeCode}");
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var detail = JsonSerializer.Deserialize<MfApiDetailResult>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (detail?.Meta == null) return null;

            var dto = new MfSchemeDto
            {
                SchemeCode = schemeCode,
                SchemeName = detail.Meta.SchemeName,
                FundHouse  = detail.Meta.FundHouse,
                Category   = detail.Meta.SchemeCategory,
                Nav        = detail.Data?.FirstOrDefault()?.Nav != null
                             ? decimal.TryParse(detail.Data![0].Nav, out var nav) ? nav : null
                             : null,
                NavDate    = detail.Data?.FirstOrDefault()?.Date
            };

            await CacheSchemeAsync(dto);
            return dto;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("mfapi.in detail failed for '{Code}': {Message}", schemeCode, ex.Message);
            return null;
        }
    }

    // ── Batch NAV fetch for ROI calculation ───────────────────────────────
    public async Task<Dictionary<string, decimal>> GetCurrentNavBatchAsync(IEnumerable<string> schemeCodes)
    {
        var result = new Dictionary<string, decimal>();
        var codes = schemeCodes.Distinct().ToList();

        // Use DB-cached NAV if it was updated today — avoids redundant API calls
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cached = await _db.MutualFundSchemes
            .Where(s => codes.Contains(s.SchemeCode) && s.Nav != null && s.NavDate == today)
            .ToListAsync();

        foreach (var s in cached)
            result[s.SchemeCode] = s.Nav!.Value;

        var missing = codes.Where(c => !result.ContainsKey(c)).ToList();

        if (missing.Count > 0)
        {
            // Pre-load any stale cached NAV as fallback in case live fetch fails
            var staleCache = await _db.MutualFundSchemes
                .Where(s => missing.Contains(s.SchemeCode) && s.Nav != null)
                .ToDictionaryAsync(s => s.SchemeCode, s => s.Nav!.Value);

            var tasks = missing.Select(code => GetSchemeDetailAsync(code)).ToList();
            var details = await Task.WhenAll(tasks);

            for (int i = 0; i < missing.Count; i++)
            {
                if (details[i]?.Nav != null)
                    result[missing[i]] = details[i]!.Nav!.Value;
                else if (staleCache.TryGetValue(missing[i], out var stalNav))
                {
                    result[missing[i]] = stalNav;
                    _logger.LogWarning("Using stale cached NAV for {Code} — live fetch returned null.", missing[i]);
                }
            }
        }

        return result;
    }

    // ── Private helpers ────────────────────────────────────────────────────
    private async Task<List<MfSchemeDto>> SearchFromCacheAsync(string query)
    {
        var lower = query.ToLower();
        return await _db.MutualFundSchemes
            .Where(s => s.SchemeName.ToLower().Contains(lower))
            .OrderBy(s => s.SchemeName)
            .Take(15)
            .Select(s => new MfSchemeDto
            {
                SchemeCode = s.SchemeCode,
                SchemeName = s.SchemeName,
                FundHouse  = s.FundHouse,
                Category   = s.Category,
                Nav        = s.Nav,
                NavDate    = s.NavDate.HasValue ? s.NavDate.Value.ToString("yyyy-MM-dd") : null
            })
            .ToListAsync();
    }

    private async Task CacheSchemeAsync(MfSchemeDto dto)
    {
        // mfapi.in returns dates as "DD-MM-YYYY" — TryParse with default culture would silently fail
        DateOnly? parsedDate = null;
        if (dto.NavDate != null &&
            DateOnly.TryParseExact(dto.NavDate, "dd-MM-yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var pd))
            parsedDate = pd;

        var existing = await _db.MutualFundSchemes.FirstOrDefaultAsync(s => s.SchemeCode == dto.SchemeCode);
        if (existing == null)
        {
            _db.MutualFundSchemes.Add(new MutualFundScheme
            {
                SchemeCode = dto.SchemeCode,
                SchemeName = dto.SchemeName,
                FundHouse  = dto.FundHouse,
                Category   = dto.Category,
                Nav        = dto.Nav,
                NavDate    = parsedDate,
                UpdatedAt  = DateTime.UtcNow
            });
        }
        else
        {
            // Always update NAV and date so the cache stays fresh
            existing.SchemeName = dto.SchemeName ?? existing.SchemeName;
            existing.FundHouse  = dto.FundHouse  ?? existing.FundHouse;
            existing.Category   = dto.Category   ?? existing.Category;
            if (dto.Nav != null)    existing.Nav     = dto.Nav;
            if (parsedDate != null) existing.NavDate = parsedDate;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
    }

    private static string ExtractFundHouse(string schemeName)
    {
        // Takes up to the first dash or parenthesis, then returns first 3 words
        var cutAt = schemeName.IndexOfAny(['-', '(']);
        var portion = cutAt > 0 ? schemeName[..cutAt].Trim() : schemeName;
        var words = portion.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Take(3));
    }

    // ── mfapi.in response shapes ───────────────────────────────────────────
    private class MfApiSearchResult
    {
        public int SchemeCode { get; set; }
        public string SchemeName { get; set; } = string.Empty;
    }

    private class MfApiDetailResult
    {
        public MfApiMeta? Meta { get; set; }
        public List<MfApiNav>? Data { get; set; }
    }

    private class MfApiMeta
    {
        public string SchemeName    { get; set; } = string.Empty;
        public string FundHouse     { get; set; } = string.Empty;
        public string SchemeCategory{ get; set; } = string.Empty;
    }

    private class MfApiNav
    {
        public string Date { get; set; } = string.Empty;
        public string Nav  { get; set; } = string.Empty;
    }
}
