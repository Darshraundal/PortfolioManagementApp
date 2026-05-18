export type AssetType = 'STOCK' | 'MF' | 'ETF';

export interface Investment {
  id: number;
  assetType: AssetType;
  fundName: string;
  isin?: string;
  schemeCode?: string;
  amountInvested: number;
  redemptionProceeds?: number;
  realizedGain?: number;
  quantity?: number;
  purchaseDate: string; // ISO date string
  withdrawalDate?: string;
  notes?: string;
  createdAt: string;

  // Live ROI — null when NAV unavailable (stocks, funds without scheme code)
  currentNav?: number;
  currentValue?: number;
  gain?: number;
  roiPct?: number;
}

export interface CreateInvestmentRequest {
  assetType: AssetType;
  fundName: string;
  isin?: string;
  schemeCode?: string;
  amountInvested: number;
  quantity?: number;
  purchaseDate: string;
  withdrawalDate?: string;
  notes?: string;
}

export interface DashboardSummary {
  totalInvested: number;
  totalFunds: number;
  largestInvestment: number;
  thisMonthInvested: number;
  allocationByType: AllocationItem[];
  monthlyTrend: MonthlyTrendItem[];
  stockConcentration: StockConcentrationItem[];
  sectorAllocation: SectorAllocationItem[];

  // Portfolio-level ROI — null when no live NAV data available
  totalCurrentValue?: number;
  totalGain?: number;
  totalRoiPct?: number;
}

export interface AllocationItem {
  type: AssetType;
  amount: number;
  percentage: number;
}

export interface MonthlyTrendItem {
  month: string; // e.g. "Jan 2026"
  amount: number;
}

export interface StockConcentrationItem {
  stockName: string;
  percentage: number;
}

export interface SectorAllocationItem {
  sector: string;
  percentage: number;
}
