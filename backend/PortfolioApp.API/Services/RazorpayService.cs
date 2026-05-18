using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PortfolioApp.API.Services;

public class RazorpayService
{
    private readonly HttpClient _http;
    private readonly string _keyId;
    private readonly string _keySecret;
    private readonly string _webhookSecret;
    private const string BaseUrl = "https://api.razorpay.com/v1";

    public string KeyId => _keyId;

    public RazorpayService(HttpClient http, IConfiguration config)
    {
        _keyId = config["Razorpay:KeyId"]
            ?? throw new InvalidOperationException("Razorpay:KeyId is not configured.");
        _keySecret = config["Razorpay:KeySecret"]
            ?? throw new InvalidOperationException("Razorpay:KeySecret is not configured.");
        _webhookSecret = config["Razorpay:WebhookSecret"] ?? string.Empty;

        _http = http;
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_keyId}:{_keySecret}"));
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
    }

    public async Task<RazorpayOrderResult> CreateOrderAsync(decimal amountInRupees)
    {
        var body = new
        {
            amount = (int)(amountInRupees * 100), // Razorpay expects paise
            currency = "INR",
            receipt = "folio_" + Guid.NewGuid().ToString("N")[..12]
        };

        var json = JsonSerializer.Serialize(body);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _http.PostAsync($"{BaseUrl}/orders", content);
        response.EnsureSuccessStatusCode();

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        return new RazorpayOrderResult
        {
            Id = root.GetProperty("id").GetString() ?? string.Empty,
            Amount = root.GetProperty("amount").GetInt32(),
            Currency = root.GetProperty("currency").GetString() ?? "INR"
        };
    }

    public bool VerifyPaymentSignature(string orderId, string paymentId, string signature)
    {
        var message = $"{orderId}|{paymentId}";
        return VerifyHmac(message, signature, _keySecret);
    }

    public bool VerifyWebhookSignature(string body, string signature)
    {
        if (string.IsNullOrEmpty(_webhookSecret)) return false;
        return VerifyHmac(body, signature, _webhookSecret);
    }

    private static bool VerifyHmac(string message, string providedSignature, string secret)
    {
        var key = Encoding.UTF8.GetBytes(secret);
        var msg = Encoding.UTF8.GetBytes(message);

        using var hmac = new HMACSHA256(key);
        var hash = hmac.ComputeHash(msg);
        var computed = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computed),
            Encoding.UTF8.GetBytes(providedSignature.ToLowerInvariant()));
    }
}

public record RazorpayOrderResult(string Id, int Amount, string Currency)
{
    public RazorpayOrderResult() : this(string.Empty, 0, "INR") { }
}
