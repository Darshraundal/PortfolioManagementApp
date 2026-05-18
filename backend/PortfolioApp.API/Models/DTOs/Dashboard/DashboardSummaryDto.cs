namespace PortfolioApp.API.Models.DTOs.Dashboard;

public class DashboardSummaryDto
{
    public decimal TotalInvested { get; set; }
    public int TotalFunds { get; set; }
    public decimal LargestInvestment { get; set; }
    public decimal ThisMonthInvested { get; set; }
    public List<AllocationItemDto> AllocationByType { get; set; } = new();
    public List<MonthlyTrendItemDto> MonthlyTrend { get; set; } = new();
    public List<StockConcentrationItemDto> StockConcentration { get; set; } = new();
    public List<SectorAllocationItemDto> SectorAllocation { get; set; } = new();

    // Portfolio-level ROI — null when no live NAV data is available
    public decimal? TotalCurrentValue { get; set; }
    public decimal? TotalGain { get; set; }
    public double? TotalRoiPct { get; set; }
}

public class AllocationItemDto
{
    public string Type { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public double Percentage { get; set; }
}

public class MonthlyTrendItemDto
{
    public string Month { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class FundMonthlyBreakdownDto
{
    public string FundName { get; set; } = string.Empty;
    public string Month { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class StockConcentrationItemDto
{
    public string StockName { get; set; } = string.Empty;
    public double Percentage { get; set; }
}

public class SectorAllocationItemDto
{
    public string Sector { get; set; } = string.Empty;
    public double Percentage { get; set; }
}
