import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CreateInvestmentRequest, DashboardSummary, Investment } from '../models/investment.model';

@Injectable({ providedIn: 'root' })
export class InvestmentService {
  private readonly apiUrl = `${environment.apiUrl}/investments`;
  private readonly dashboardUrl = `${environment.apiUrl}/dashboard`;

  constructor(private http: HttpClient) {}

  getAll(): Observable<Investment[]> {
    return this.http.get<Investment[]>(this.apiUrl);
  }

  create(request: CreateInvestmentRequest): Observable<Investment> {
    return this.http.post<Investment>(this.apiUrl, request);
  }

  update(id: number, request: CreateInvestmentRequest): Observable<Investment> {
    return this.http.put<Investment>(`${this.apiUrl}/${id}`, request);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }

  getDashboardSummary(): Observable<DashboardSummary> {
    return this.http.get<DashboardSummary>(`${this.dashboardUrl}/summary`);
  }

  importCas(file: File, password: string = ''): Observable<{ imported: number; message: string }> {
    const form = new FormData();
    form.append('file', file, file.name);
    form.append('password', password);
    return this.http.post<{ imported: number; message: string }>(`${this.apiUrl}/import-cas`, form);
  }
}
