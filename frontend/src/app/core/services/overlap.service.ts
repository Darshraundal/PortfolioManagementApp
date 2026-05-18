import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface OverlapResult {
  diversificationScore: number;
  diversificationLabel: string;
  totalUniqueStocks: number;
  totalCommonStocks: number;
  funds: FundSummary[];
  pairwiseOverlaps: PairOverlap[];
  commonHoldings: CommonHolding[];
  sectorConcentration: SectorWeight[];
}

export interface FundSummary {
  schemeCode: string;
  schemeName: string;
  totalHoldings: number;
}

export interface PairOverlap {
  fund1Code: string;
  fund2Code: string;
  fund1Name: string;
  fund2Name: string;
  overlapPercent: number;
  commonStocks: number;
}

export interface CommonHolding {
  stockName: string;
  sector?: string;
  weightByFund: Record<string, number>;
}

export interface SectorWeight {
  sector: string;
  totalWeight: number;
}

@Injectable({ providedIn: 'root' })
export class OverlapService {
  private base = environment.apiUrl;

  constructor(private http: HttpClient) {}

  analyze(schemeCodes: string[]): Observable<OverlapResult> {
    return this.http.post<OverlapResult>(`${this.base}/overlap/analyze`, { schemeCodes });
  }

  seedFundData(): Observable<any> {
    return this.http.post(`${this.base}/overlap/seed`, {});
  }
}
