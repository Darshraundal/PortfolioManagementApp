namespace PortfolioApp.API.Models.DTOs.Investment;

public class InvestmentDto
{
    public int Id { get; set; }
    public string AssetType { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public string? Isin { get; set; }
    public string? SchemeCode { get; set; }
    public decimal AmountInvested { get; set; }
    public decimal RedemptionProceeds { get; set; }
    public decimal RealizedGain => RedemptionProceeds - AmountInvested;
    public decimal? Quantity { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public DateOnly? WithdrawalDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }

    // Live ROI fields — null when NAV is unavailable (stocks, funds without scheme code)
    public decimal? CurrentNav { get; set; }
    public decimal? CurrentValue { get; set; }
    public decimal? Gain { get; set; }
    public double? RoiPct { get; set; }
}
