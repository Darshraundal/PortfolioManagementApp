using System.Text;
using System.Text.Json;

namespace PortfolioApp.API.Services;

public class GeminiService
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly ILogger<GeminiService> _logger;

    private const string Model = "gemini-2.0-flash";
    // Serializes all Gemini calls across requests to avoid simultaneous RPM bursts
    private static readonly SemaphoreSlim _semaphore = new(1, 1);
    private const string SystemInstruction =
        "You are a portfolio analytics assistant for Indian retail investors. " +
        "Provide factual observations about the portfolio data only. " +
        "Never recommend buying or selling any security. " +
        "Use Indian numbering for amounts (lakhs, crores). " +
        "Keep your response under 150 words and be specific with the numbers provided.";

    public GeminiService(HttpClient http, IConfiguration config, ILogger<GeminiService> logger)
    {
        _http = http;
        _logger = logger;
        _apiKey = config["Gemini:ApiKey"]
            ?? throw new InvalidOperationException("Gemini:ApiKey is not configured.");
    }

    public async Task<string> GenerateInsightAsync(string prompt)
    {
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Model}:generateContent?key={_apiKey}";

        var requestBody = new
        {
            system_instruction = new { parts = new[] { new { text = SystemInstruction } } },
            contents = new[] { new { parts = new[] { new { text = prompt } } } },
            generationConfig = new { maxOutputTokens = 300, temperature = 0.3 }
        };

        var json = JsonSerializer.Serialize(requestBody);

        // Wait up to 30 s for the semaphore; prevents concurrent Gemini calls that trigger 429
        if (!await _semaphore.WaitAsync(TimeSpan.FromSeconds(30)))
            throw new InvalidOperationException("Another insight is being generated. Please wait a moment and try again.");

        int[] retryDelaysMs = [3000, 8000];
        try
        {
            for (int attempt = 0; attempt <= retryDelaysMs.Length; attempt++)
            {
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _http.PostAsync(url, content);

                if (response.IsSuccessStatusCode)
                {
                    var responseJson = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(responseJson);
                    return doc.RootElement
                        .GetProperty("candidates")[0]
                        .GetProperty("content")
                        .GetProperty("parts")[0]
                        .GetProperty("text")
                        .GetString() ?? "No insight generated.";
                }

                var errorBody = await response.Content.ReadAsStringAsync();

                if ((int)response.StatusCode == 429)
                {
                    var geminiMessage = ParseGeminiErrorMessage(errorBody);
                    _logger.LogWarning("Gemini 429 (attempt {Attempt}/{Total}): {GeminiMessage}",
                        attempt + 1, retryDelaysMs.Length + 1, geminiMessage);

                    // Daily/monthly quota exhausted — retrying won't help
                    if (geminiMessage.Contains("quota", StringComparison.OrdinalIgnoreCase) &&
                        !geminiMessage.Contains("per minute", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Gemini API daily quota has been exhausted. Please try again tomorrow or upgrade your Gemini API plan.");

                    if (attempt < retryDelaysMs.Length)
                    {
                        var retryAfterMs = response.Headers.RetryAfter?.Delta?.TotalMilliseconds;
                        var delay = retryAfterMs.HasValue ? (int)retryAfterMs.Value : retryDelaysMs[attempt];
                        _logger.LogWarning("Rate-limited; retrying after {Delay}ms", delay);
                        await Task.Delay(delay);
                        continue;
                    }

                    throw new InvalidOperationException("The AI service is temporarily rate-limited. Please wait a minute and try again.");
                }

                _logger.LogWarning("Gemini API error {Status}: {Error}", response.StatusCode, errorBody);
                throw new InvalidOperationException($"Gemini API returned {(int)response.StatusCode}.");
            }
        }
        finally
        {
            _semaphore.Release();
        }

        throw new InvalidOperationException("The AI service is temporarily rate-limited. Please wait a minute and try again.");
    }

    private static string ParseGeminiErrorMessage(string errorBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(errorBody);
            return doc.RootElement
                .GetProperty("error")
                .GetProperty("message")
                .GetString() ?? errorBody;
        }
        catch
        {
            return errorBody;
        }
    }
}
