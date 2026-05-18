using System.ComponentModel.DataAnnotations;

namespace PortfolioApp.API.Models.DTOs.Investment;

public class CreateInvestmentDto
{
    [Required]
    public string AssetType { get; set; } = string.Empty; // STOCK, MF, ETF

    [Required]
    [StringLength(255)]
    public string FundName { get; set; } = string.Empty;

    public string? Isin { get; set; }
    public string? SchemeCode { get; set; }

    [Required]
    [Range(1, double.MaxValue, ErrorMessage = "Amount must be greater than 0.")]
    public decimal AmountInvested { get; set; }

    public decimal? Quantity { get; set; }

    [Required]
    public DateOnly PurchaseDate { get; set; }

    public DateOnly? WithdrawalDate { get; set; }

    public string? Notes { get; set; }
}
