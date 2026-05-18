using System.Text;
using System.Text.Json;

namespace PortfolioApp.API.Services;

public class GeminiService
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly ILogger<GeminiService> _logger;

    private const string Model = "gemini-2.0-flash";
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
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _http.PostAsync(url, content);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            _logger.LogWarning("Gemini API error {Status}: {Error}", response.StatusCode, error);
            throw new InvalidOperationException($"Gemini API returned {(int)response.StatusCode}.");
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);

        return doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? "No insight generated.";
    }
}
