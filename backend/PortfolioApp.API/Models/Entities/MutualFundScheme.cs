namespace PortfolioApp.API.Models.Entities;

public class MutualFundScheme
{
    public int Id { get; set; }
    public string SchemeCode { get; set; } = string.Empty;
    public string SchemeName { get; set; } = string.Empty;
    public string? FundHouse { get; set; }
    public string? Category { get; set; }
    public decimal? Nav { get; set; }
    public DateOnly? NavDate { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
