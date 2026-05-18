import { Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { Subject } from 'rxjs';
import { debounceTime, distinctUntilChanged, switchMap, takeUntil } from 'rxjs/operators';
import { MfScheme, MfSchemeService } from '../../core/services/mf-scheme.service';
import { OverlapResult, OverlapService, FundSummary } from '../../core/services/overlap.service';
import { MatSnackBar } from '@angular/material/snack-bar';

declare const ApexCharts: any;

@Component({
  selector: 'app-overlap-analysis',
  standalone: false,
  templateUrl: './overlap-analysis.component.html',
  styleUrl: './overlap-analysis.component.scss'
})
export class OverlapAnalysisComponent implements OnInit, OnDestroy {
  @ViewChild('sectorChartEl') sectorChartEl!: ElementRef;

  // Fund search state
  searchQuery = '';
  suggestions: MfScheme[] = [];
  isSearching = false;
  selectedFunds: MfScheme[] = [];
  searchInput$ = new Subject<string>();
  private destroy$ = new Subject<void>();

  // Analysis state
  isAnalyzing = false;
  isSeeding = false;
  result: OverlapResult | null = null;
  errorMsg = '';

  // Table columns
  commonHoldingColumns: string[] = [];

  private sectorChart: any = null;

  constructor(
    private mfSchemeService: MfSchemeService,
    private overlapService: OverlapService,
    private snackBar: MatSnackBar
  ) {}

  ngOnInit(): void {
    this.searchInput$.pipe(
      debounceTime(300),
      distinctUntilChanged(),
      switchMap(query => {
        if (!query || query.length < 2) { this.suggestions = []; return []; }
        this.isSearching = true;
        return this.mfSchemeService.search(query);
      }),
      takeUntil(this.destroy$)
    ).subscribe(results => {
      this.suggestions = results.filter(r => !this.selectedFunds.some(s => s.schemeCode === r.schemeCode));
      this.isSearching = false;
    });
  }

  onSearchChange(): void {
    this.searchInput$.next(this.searchQuery);
  }

  selectFund(fund: MfScheme): void {
    if (this.selectedFunds.length >= 5) {
      this.snackBar.open('Maximum 5 funds allowed.', 'OK', { duration: 2500 });
      return;
    }
    if (!this.selectedFunds.some(f => f.schemeCode === fund.schemeCode)) {
      this.selectedFunds.push(fund);
    }
    this.searchQuery = '';
    this.suggestions = [];
    this.result = null;
    this.errorMsg = '';
  }

  removeFund(fund: MfScheme): void {
    this.selectedFunds = this.selectedFunds.filter(f => f.schemeCode !== fund.schemeCode);
    this.result = null;
    this.errorMsg = '';
  }

  analyze(): void {
    if (this.selectedFunds.length < 2) return;
    this.isAnalyzing = true;
    this.result = null;
    this.errorMsg = '';

    const codes = this.selectedFunds.map(f => f.schemeCode);
    this.overlapService.analyze(codes).subscribe({
      next: (res) => {
        this.result = res;
        this.isAnalyzing = false;
        this.commonHoldingColumns = ['stock', 'sector', ...codes];
        setTimeout(() => this.renderSectorChart(res), 100);
      },
      error: (err) => {
        this.isAnalyzing = false;
        this.errorMsg = err?.error?.message || err?.error?.detail || 'Analysis failed. Try seeding fund data first.';
      }
    });
  }

  seedData(): void {
    this.isSeeding = true;
    this.overlapService.seedFundData().subscribe({
      next: (res) => {
        this.isSeeding = false;
        this.snackBar.open(res.message, 'OK', { duration: 4000 });
      },
      error: () => {
        this.isSeeding = false;
        this.snackBar.open('Seed failed. Check backend connection.', 'Dismiss', { duration: 4000 });
      }
    });
  }

  getFundName(code: string): string {
    return this.result?.funds.find(f => f.schemeCode === code)?.schemeName ?? code;
  }

  getFundShortName(fund: FundSummary): string {
    const parts = fund.schemeName.split('-')[0].trim().split(' ');
    return parts.slice(0, 3).join(' ');
  }

  scoreColor(): string {
    const s = this.result?.diversificationScore ?? 0;
    if (s >= 70) return '#4ADE80';
    if (s >= 40) return '#FACC15';
    return '#F87171';
  }

  private renderSectorChart(res: OverlapResult): void {
    if (!this.sectorChartEl?.nativeElement) return;
    if (this.sectorChart) { this.sectorChart.destroy(); this.sectorChart = null; }

    const labels = res.sectorConcentration.map(s => s.sector);
    const series = res.sectorConcentration.map(s => Number(s.totalWeight.toFixed(2)));

    this.sectorChart = new ApexCharts(this.sectorChartEl.nativeElement, {
      chart: { type: 'donut', height: 320, background: 'transparent',
        animations: { enabled: true, speed: 600 } },
      series,
      labels,
      colors: ['#7C6EF8','#4ADE80','#38BDF8','#FB923C','#F472B6','#FACC15','#A78BFA','#34D399','#60A5FA','#F87171'],
      legend: { position: 'bottom', labels: { colors: '#94a3b8' }, fontSize: '12px' },
      dataLabels: { enabled: true, style: { fontSize: '11px' },
        formatter: (val: number) => val.toFixed(1) + '%' },
      plotOptions: { pie: { donut: { size: '60%',
        labels: { show: true, total: { show: true, label: 'Top Sector',
          color: '#94a3b8', formatter: () => labels[0] ?? '' } } } } },
      tooltip: { y: { formatter: (v: number) => v.toFixed(2) + '%' } },
      theme: { mode: 'dark' }
    });
    this.sectorChart.render();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    if (this.sectorChart) this.sectorChart.destroy();
  }
}
