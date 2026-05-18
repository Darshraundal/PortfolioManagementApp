import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { environment } from '../../../environments/environment';

export interface MfScheme {
  schemeCode: string;
  schemeName: string;
  fundHouse?: string;
  category?: string;
  nav?: number;
  navDate?: string;
}

export interface MfStatus {
  count: number;
  isFullyLoaded: boolean;
}

export interface MfImportResult {
  imported: number;
  total: number;
  message: string;
}

@Injectable({ providedIn: 'root' })
export class MfSchemeService {
  private base = environment.apiUrl;

  constructor(private http: HttpClient) {}

  search(query: string): Observable<MfScheme[]> {
    if (!query || query.length < 2) return of([]);
    return this.http.get<MfScheme[]>(`${this.base}/mf/search?q=${encodeURIComponent(query)}`).pipe(
      catchError(() => of([]))
    );
  }

  getDetail(schemeCode: string): Observable<MfScheme | null> {
    return this.http.get<MfScheme>(`${this.base}/mf/${schemeCode}`).pipe(
      catchError(() => of(null))
    );
  }

  getStatus(): Observable<MfStatus> {
    return this.http.get<MfStatus>(`${this.base}/mf/status`).pipe(
      catchError(() => of({ count: 0, isFullyLoaded: false }))
    );
  }

  importAll(): Observable<MfImportResult> {
    return this.http.post<MfImportResult>(`${this.base}/mf/import-all`, {});
  }
}
