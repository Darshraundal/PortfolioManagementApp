namespace PortfolioApp.API.Models.DTOs.MfScheme;

public class MfSchemeDto
{
    public string SchemeCode { get; set; } = string.Empty;
    public string SchemeName { get; set; } = string.Empty;
    public string? FundHouse { get; set; }
    public string? Category { get; set; }
    public decimal? Nav { get; set; }
    public string? NavDate { get; set; }
}
