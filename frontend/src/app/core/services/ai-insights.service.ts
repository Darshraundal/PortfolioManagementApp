import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, catchError, of } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface AiInsightResult {
  insightType: string;
  text: string;
  generatedAt: string;
  usageUsed: number;
  usageLimit: number;
}

export interface AiUsage {
  used: number;
  limit: number;
}

@Injectable({ providedIn: 'root' })
export class AiInsightsService {
  private base = environment.apiUrl;

  constructor(private http: HttpClient) {}

  getUsage(): Observable<AiUsage> {
    return this.http.get<AiUsage>(`${this.base}/insights/usage`).pipe(
      catchError(() => of({ used: 0, limit: 50 }))
    );
  }

  generate(insightType: string): Observable<AiInsightResult> {
    return this.http.post<AiInsightResult>(`${this.base}/insights/generate`, { insightType });
  }
}
