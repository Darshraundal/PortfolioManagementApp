namespace PortfolioApp.API.Models.Entities;

public class FundHolding
{
    public int Id { get; set; }
    public string SchemeCode { get; set; } = string.Empty;
    public string StockName { get; set; } = string.Empty;
    public decimal Percentage { get; set; }
    public string? Sector { get; set; }
    public DateOnly AsOfDate { get; set; }
}
