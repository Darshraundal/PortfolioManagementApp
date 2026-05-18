namespace PortfolioApp.API.Models.Entities;

public class Investment
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string AssetType { get; set; } = string.Empty; // STOCK, MF, ETF
    public string FundName { get; set; } = string.Empty;
    public string? Isin { get; set; }
    public string? SchemeCode { get; set; }
    public decimal AmountInvested { get; set; }
    public decimal? Quantity { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public DateOnly? WithdrawalDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
