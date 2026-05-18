namespace PortfolioApp.API.Models.DTOs.Overlap;

public class OverlapResultDto
{
    public int DiversificationScore { get; set; }       // 0-100
    public string DiversificationLabel { get; set; } = string.Empty; // High / Moderate / Low
    public int TotalUniqueStocks { get; set; }
    public int TotalCommonStocks { get; set; }
    public List<FundSummaryDto> Funds { get; set; } = new();
    public List<PairOverlapDto> PairwiseOverlaps { get; set; } = new();
    public List<CommonHoldingDto> CommonHoldings { get; set; } = new();
    public List<SectorWeightDto> SectorConcentration { get; set; } = new();
}

public class FundSummaryDto
{
    public string SchemeCode { get; set; } = string.Empty;
    public string SchemeName { get; set; } = string.Empty;
    public int TotalHoldings { get; set; }
}

public class PairOverlapDto
{
    public string Fund1Code { get; set; } = string.Empty;
    public string Fund2Code { get; set; } = string.Empty;
    public string Fund1Name { get; set; } = string.Empty;
    public string Fund2Name { get; set; } = string.Empty;
    public decimal OverlapPercent { get; set; }
    public int CommonStocks { get; set; }
}

public class CommonHoldingDto
{
    public string StockName { get; set; } = string.Empty;
    public string? Sector { get; set; }
    public Dictionary<string, decimal> WeightByFund { get; set; } = new();
}

public class SectorWeightDto
{
    public string Sector { get; set; } = string.Empty;
    public decimal TotalWeight { get; set; }
}
