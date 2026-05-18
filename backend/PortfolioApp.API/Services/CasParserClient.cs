using System.Text.Json;
using System.Text.Json.Serialization;

namespace PortfolioApp.API.Services;

public class CasParserClient
{
    private readonly HttpClient _http;
    private readonly ILogger<CasParserClient> _logger;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public CasParserClient(HttpClient http, ILogger<CasParserClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<CasParseResult?> ParseAsync(IFormFile file, string? password = null)
    {
        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms);
            bytes = ms.ToArray();
        }

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", file.FileName);
        form.Add(new StringContent(password?.Trim() ?? ""), "password");

        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsync("parse", form);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CAS parser service unreachable at {BaseAddress}", _http.BaseAddress);
            throw new InvalidOperationException(
                "CAS parser service is unavailable. Make sure it is running on port 8001.");
        }

        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            var detail = "Failed to parse the CAS PDF.";
            try
            {
                var err = JsonSerializer.Deserialize<FastApiError>(body, JsonOpts);
                if (!string.IsNullOrWhiteSpace(err?.Detail))
                    detail = err.Detail;
            }
            catch { }
            throw new InvalidOperationException(detail);
        }

        var result = JsonSerializer.Deserialize<CasParseResult>(body, JsonOpts);
        _logger.LogInformation("CAS parsed: {Count} holdings for {Name}",
            result?.Folios.Count ?? 0, result?.InvestorName ?? "unknown investor");
        return result;
    }
}

internal sealed class FastApiError
{
    [JsonPropertyName("detail")]
    public string? Detail { get; set; }
}

public class CasParseResult
{
    public string? PanMasked { get; set; }
    public string? InvestorName { get; set; }
    public List<CasFolio> Folios { get; set; } = new();
}

public class CasTransaction
{
    [JsonPropertyName("date")]
    public string Date { get; set; } = string.Empty;

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }
}

public class CasFolio
{
    public string? SchemeCode { get; set; }
    public string SchemeName { get; set; } = string.Empty;
    public string? Isin { get; set; }
    public decimal Units { get; set; }
    public decimal Nav { get; set; }
    public decimal Value { get; set; }

    [JsonPropertyName("purchase_date")]
    public string? PurchaseDate { get; set; }

    [JsonPropertyName("transactions")]
    public List<CasTransaction> Transactions { get; set; } = new();
}
