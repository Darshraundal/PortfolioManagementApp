import { Component, OnInit, OnDestroy, AfterViewChecked, ElementRef, ViewChild } from '@angular/core';
import ApexCharts from 'apexcharts';
import { InvestmentService } from '../../core/services/investment.service';
import { DashboardSummary } from '../../core/models/investment.model';

@Component({
  selector: 'app-dashboard',
  standalone: false,
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit, AfterViewChecked, OnDestroy {
  @ViewChild('donutChartEl') donutChartEl?: ElementRef;
  @ViewChild('sectorChartEl') sectorChartEl?: ElementRef;

  summary: DashboardSummary | null = null;
  isLoading = true;
  stockMaxPct = 1;

  private donutChart?: ApexCharts;
  private sectorChart?: ApexCharts;
  private pendingChartData: DashboardSummary | null = null;

  readonly SECTOR_COLORS = [
    '#F4C874', '#F4A56A', '#E87A7A', '#C47CB5', '#9E9E9E',
    '#7C6EF8', '#22D3EE', '#4ADE80', '#FDE047', '#FB923C'
  ];

  constructor(private investmentService: InvestmentService) {}

  ngOnInit(): void {
    this.investmentService.getDashboardSummary().subscribe({
      next: (data) => {
        this.summary = data;
        this.isLoading = false;
        this.pendingChartData = data;
        const tops = (data.stockConcentration ?? []).filter(s => s.stockName !== 'Other stocks');
        this.stockMaxPct = tops.length ? Math.max(...tops.map(s => s.percentage)) : 1;
      },
      error: () => { this.isLoading = false; }
    });
  }

  ngAfterViewChecked(): void {
    if (this.pendingChartData && this.donutChartEl?.nativeElement) {
      this.renderCharts(this.pendingChartData);
      this.pendingChartData = null;
    }
  }

  getSectorColor(index: number): string {
    return this.SECTOR_COLORS[index % this.SECTOR_COLORS.length];
  }

  getStockBarWidth(pct: number): string {
    return `${Math.min(100, (pct / this.stockMaxPct) * 100)}%`;
  }

  private renderCharts(data: DashboardSummary): void {
    this.donutChart?.destroy();
    this.sectorChart?.destroy();

    if (data.allocationByType?.length && this.donutChartEl?.nativeElement) {
      this.donutChart = new ApexCharts(this.donutChartEl.nativeElement, {
        chart: { type: 'donut', height: 300, background: 'transparent' },
        theme: { mode: 'dark' },
        series: data.allocationByType.map(a => Number(a.amount)),
        labels: data.allocationByType.map(a => a.type),
        colors: ['#7C6EF8', '#22D3EE', '#4ADE80'],
        stroke: { colors: ['#111118'] },
        legend: { position: 'bottom', labels: { colors: '#9999BB' } },
        dataLabels: { style: { colors: ['#fff'] } },
        plotOptions: { pie: { donut: { size: '65%' } } },
        tooltip: { theme: 'dark' }
      });
      this.donutChart.render();
    }

    if (data.sectorAllocation?.length && this.sectorChartEl?.nativeElement) {
      const colors = this.SECTOR_COLORS.slice(0, data.sectorAllocation.length);
      this.sectorChart = new ApexCharts(this.sectorChartEl.nativeElement, {
        chart: { type: 'donut', height: 260, background: 'transparent' },
        theme: { mode: 'dark' },
        series: data.sectorAllocation.map(s => s.percentage),
        labels: data.sectorAllocation.map(s => s.sector),
        colors,
        stroke: { colors: ['#111118'] },
        legend: { show: false },
        dataLabels: { enabled: false },
        plotOptions: { pie: { donut: { size: '60%' } } },
        tooltip: { theme: 'dark', y: { formatter: (v: number) => v.toFixed(2) + '%' } }
      });
      this.sectorChart.render();
    }
  }

  ngOnDestroy(): void {
    this.donutChart?.destroy();
    this.sectorChart?.destroy();
  }
}
