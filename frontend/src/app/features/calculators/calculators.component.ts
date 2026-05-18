import { Component, OnInit, OnDestroy, ViewChild, ElementRef, AfterViewInit } from '@angular/core';
import { FormBuilder, FormGroup, FormArray, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject } from 'rxjs';
import { debounceTime, distinctUntilChanged, takeUntil } from 'rxjs/operators';
import ApexCharts from 'apexcharts';
import {
  CalculatorService, SipResult, LumpsumResult,
  StepUpResult, SwpResult, GoalResult, XirrResult
} from './calculator.service';

@Component({
  selector: 'app-calculators',
  standalone: false,
  templateUrl: './calculators.component.html',
  styleUrl: './calculators.component.scss'
})
export class CalculatorsComponent implements OnInit, OnDestroy, AfterViewInit {
  @ViewChild('sipChart')    sipChartEl!: ElementRef;
  @ViewChild('lsChart')     lsChartEl!: ElementRef;
  @ViewChild('suChart')     suChartEl!: ElementRef;
  @ViewChild('swpChart')    swpChartEl!: ElementRef;
  @ViewChild('goalChart')   goalChartEl!: ElementRef;

  selectedTab = 0;
  private charts: Record<number, ApexCharts | null> = {};
  private destroy$ = new Subject<void>();

  // ── Forms ────────────────────────────────────────────────────────────────
  sipForm!: FormGroup;
  lsForm!: FormGroup;
  suForm!: FormGroup;
  swpForm!: FormGroup;
  goalForm!: FormGroup;
  xirrForm!: FormGroup;

  // ── Results ──────────────────────────────────────────────────────────────
  sipResult: SipResult | null = null;
  lsResult: LumpsumResult | null = null;
  suResult: StepUpResult | null = null;
  swpResult: SwpResult | null = null;
  goalResult: GoalResult | null = null;
  xirrResult: XirrResult | null = null;

  constructor(
    private fb: FormBuilder,
    private calc: CalculatorService,
    private route: ActivatedRoute,
    private router: Router
  ) {}

  ngOnInit(): void {
    this.buildForms();
    this.subscribeToChanges();

    // Restore tab from URL
    this.route.queryParams.pipe(takeUntil(this.destroy$)).subscribe(p => {
      if (p['tab']) this.selectedTab = +p['tab'];
    });

    // Initial calc
    this.recalcSip();
    this.recalcLs();
    this.recalcSu();
    this.recalcSwp();
    this.recalcGoal();
  }

  ngAfterViewInit(): void {
    setTimeout(() => this.renderChart(this.selectedTab), 100);
  }

  private buildForms(): void {
    const pos = [Validators.required, Validators.min(1)];

    this.sipForm = this.fb.group({
      monthly: [5000,  pos],
      rate:    [12,    [Validators.required, Validators.min(0.1), Validators.max(50)]],
      years:   [10,    [Validators.required, Validators.min(1),   Validators.max(40)]]
    });

    this.lsForm = this.fb.group({
      principal: [100000, pos],
      rate:      [12,     [Validators.required, Validators.min(0.1), Validators.max(50)]],
      years:     [10,     [Validators.required, Validators.min(1),   Validators.max(40)]]
    });

    this.suForm = this.fb.group({
      monthly: [5000,  pos],
      stepUp:  [10,    [Validators.required, Validators.min(0), Validators.max(50)]],
      rate:    [12,    [Validators.required, Validators.min(0.1), Validators.max(50)]],
      years:   [10,    [Validators.required, Validators.min(1),   Validators.max(30)]]
    });

    this.swpForm = this.fb.group({
      corpus:   [1000000, pos],
      monthly:  [10000,   pos],
      rate:     [8,       [Validators.required, Validators.min(0), Validators.max(30)]]
    });

    this.goalForm = this.fb.group({
      target:  [5000000, pos],
      rate:    [12,      [Validators.required, Validators.min(0.1), Validators.max(50)]],
      years:   [10,      [Validators.required, Validators.min(1),   Validators.max(40)]]
    });

    this.xirrForm = this.fb.group({
      rows: this.fb.array([
        this.newXirrRow('2023-01-01', -100000),
        this.newXirrRow('2023-07-01', -50000),
        this.newXirrRow('2024-01-01', 180000),
      ])
    });
  }

  private subscribeToChanges(): void {
    const delay = debounceTime<any>(250);
    this.sipForm.valueChanges .pipe(delay, takeUntil(this.destroy$)).subscribe(() => { this.recalcSip();  if (this.selectedTab === 0) this.refreshChart(0); });
    this.lsForm.valueChanges  .pipe(delay, takeUntil(this.destroy$)).subscribe(() => { this.recalcLs();   if (this.selectedTab === 1) this.refreshChart(1); });
    this.suForm.valueChanges  .pipe(delay, takeUntil(this.destroy$)).subscribe(() => { this.recalcSu();   if (this.selectedTab === 2) this.refreshChart(2); });
    this.swpForm.valueChanges .pipe(delay, takeUntil(this.destroy$)).subscribe(() => { this.recalcSwp();  if (this.selectedTab === 3) this.refreshChart(3); });
    this.goalForm.valueChanges.pipe(delay, takeUntil(this.destroy$)).subscribe(() => { this.recalcGoal(); if (this.selectedTab === 4) this.refreshChart(4); });
    this.xirrForm.valueChanges.pipe(delay, takeUntil(this.destroy$)).subscribe(() => this.recalcXirr());
  }

  // ── Recalculate ───────────────────────────────────────────────────────────
  private recalcSip(): void {
    if (this.sipForm.invalid) return;
    const { monthly, rate, years } = this.sipForm.value;
    this.sipResult = this.calc.calculateSip(+monthly, +rate, +years);
  }

  private recalcLs(): void {
    if (this.lsForm.invalid) return;
    const { principal, rate, years } = this.lsForm.value;
    this.lsResult = this.calc.calculateLumpsum(+principal, +rate, +years);
  }

  private recalcSu(): void {
    if (this.suForm.invalid) return;
    const { monthly, stepUp, rate, years } = this.suForm.value;
    this.suResult = this.calc.calculateStepUpSip(+monthly, +stepUp, +rate, +years);
  }

  private recalcSwp(): void {
    if (this.swpForm.invalid) return;
    const { corpus, monthly, rate } = this.swpForm.value;
    this.swpResult = this.calc.calculateSwp(+corpus, +monthly, +rate);
  }

  private recalcGoal(): void {
    if (this.goalForm.invalid) return;
    const { target, rate, years } = this.goalForm.value;
    this.goalResult = this.calc.calculateGoalSip(+target, +rate, +years);
  }

  recalcXirr(): void {
    const rows: any[] = this.xirrRows.controls
      .map(c => c.value)
      .filter(r => r.date && r.amount != null);
    if (rows.length < 2) return;
    const cfs = rows.map(r => ({ date: new Date(r.date), amount: +r.amount }));
    this.xirrResult = this.calc.calculateXirr(cfs);
  }

  // ── XIRR form array helpers ───────────────────────────────────────────────
  get xirrRows(): FormArray { return this.xirrForm.get('rows') as FormArray; }

  newXirrRow(date = '', amount: number | null = null): FormGroup {
    return this.fb.group({
      date:   [date,   Validators.required],
      amount: [amount, Validators.required]
    });
  }

  addXirrRow(): void { this.xirrRows.push(this.newXirrRow()); }

  removeXirrRow(i: number): void {
    if (this.xirrRows.length > 2) this.xirrRows.removeAt(i);
  }

  // ── Tab change ────────────────────────────────────────────────────────────
  onTabChange(index: number): void {
    this.selectedTab = index;
    this.router.navigate([], { queryParams: { tab: index }, replaceUrl: true });
    setTimeout(() => this.renderChart(index), 100);
  }

  // ── Chart rendering ───────────────────────────────────────────────────────
  private renderChart(tab: number): void {
    if (this.charts[tab]) { this.charts[tab]!.destroy(); this.charts[tab] = null; }

    switch (tab) {
      case 0: if (this.sipResult  && this.sipChartEl)  this.charts[0] = this.createAreaChart(this.sipChartEl,  this.sipAreaSeries());  break;
      case 1: if (this.lsResult   && this.lsChartEl)   this.charts[1] = this.createAreaChart(this.lsChartEl,   this.lsAreaSeries());   break;
      case 2: if (this.suResult   && this.suChartEl)   this.charts[2] = this.createAreaChart(this.suChartEl,   this.suAreaSeries());   break;
      case 3: if (this.swpResult  && this.swpChartEl)  this.charts[3] = this.createSwpChart(this.swpChartEl);  break;
      case 4: if (this.goalResult && this.goalChartEl) this.charts[4] = this.createAreaChart(this.goalChartEl, this.goalAreaSeries()); break;
    }
  }

  private refreshChart(tab: number): void {
    this.renderChart(tab);
  }

  private sipAreaSeries() {
    const g = this.sipResult!.growth;
    return {
      categories: g.map(p => `Yr ${p.year}`),
      series: [
        { name: 'Invested',    data: g.map(p => p.invested) },
        { name: 'Total Value', data: g.map(p => p.total) }
      ]
    };
  }

  private lsAreaSeries() {
    const g = this.lsResult!.growth;
    return {
      categories: g.map(p => `Yr ${p.year}`),
      series: [
        { name: 'Invested',    data: g.map(() => this.lsResult!.invested) },
        { name: 'Total Value', data: g.map(p => p.total) }
      ]
    };
  }

  private suAreaSeries() {
    const g = this.suResult!.growth;
    return {
      categories: g.map(p => `Yr ${p.year}`),
      series: [
        { name: 'Step-Up SIP',  data: g.map(p => p.stepUp) },
        { name: 'Regular SIP',  data: g.map(p => p.regular) },
        { name: 'Invested',     data: g.map(p => p.investedStepUp) }
      ]
    };
  }

  private goalAreaSeries() {
    const g = this.goalResult!.growth;
    return {
      categories: g.map(p => `Yr ${p.year}`),
      series: [
        { name: 'Invested',    data: g.map(p => p.invested) },
        { name: 'Total Value', data: g.map(p => p.total) }
      ]
    };
  }

  private createAreaChart(el: ElementRef, data: { categories: string[]; series: any[] }): ApexCharts {
    const colors = ['#7C6EF8', '#4ADE80', '#FB923C'];
    const tickAmount = Math.min(data.categories.length, 10);
    const chart = new ApexCharts(el.nativeElement, {
      chart: { type: 'area', height: 260, background: 'transparent', toolbar: { show: false },
        animations: { enabled: true, speed: 500 } },
      series: data.series,
      xaxis: { categories: data.categories,
        tickAmount,
        labels: { style: { colors: '#64748b' }, rotate: 0, hideOverlappingLabels: true },
        axisBorder: { color: '#334155' }, axisTicks: { color: '#334155' } },
      yaxis: { labels: { style: { colors: '#64748b' },
        formatter: (v: number) => v >= 1_00_000 ? '₹' + (v / 1_00_000).toFixed(1) + 'L' : '₹' + v.toLocaleString('en-IN') } },
      colors,
      dataLabels: { enabled: false },
      fill: { type: 'gradient', gradient: { opacityFrom: 0.35, opacityTo: 0.05, shadeIntensity: 1 } },
      stroke: { curve: 'smooth', width: 2 },
      markers: { size: 0, hover: { size: 6, sizeOffset: 2 } },
      legend: { labels: { colors: '#94a3b8' } },
      grid: { borderColor: '#1e293b', strokeDashArray: 4 },
      tooltip: { theme: 'dark', shared: true, intersect: false,
        y: { formatter: (v: number) => '₹' + v.toLocaleString('en-IN') } },
      theme: { mode: 'dark' }
    });
    chart.render();
    return chart;
  }

  private createSwpChart(el: ElementRef): ApexCharts {
    const pts = this.swpResult!.corpusDeplete;
    const categories = pts.map(p => `Yr ${Math.ceil(p.month / 12)}`);
    const tickAmount = Math.min(categories.length, 10);
    const chart = new ApexCharts(el.nativeElement, {
      chart: { type: 'area', height: 260, background: 'transparent', toolbar: { show: false },
        animations: { enabled: true, speed: 500 } },
      series: [{ name: 'Remaining Corpus', data: pts.map(p => p.corpus) }],
      xaxis: { categories,
        tickAmount,
        labels: { style: { colors: '#64748b' }, hideOverlappingLabels: true },
        axisBorder: { color: '#334155' } },
      yaxis: { labels: { style: { colors: '#64748b' },
        formatter: (v: number) => '₹' + (v / 1_00_000).toFixed(1) + 'L' } },
      colors: ['#F87171'],
      dataLabels: { enabled: false },
      fill: { type: 'gradient', gradient: { opacityFrom: 0.35, opacityTo: 0.02 } },
      stroke: { curve: 'smooth', width: 2 },
      markers: { size: 0, hover: { size: 6, sizeOffset: 2 } },
      legend: { labels: { colors: '#94a3b8' } },
      grid: { borderColor: '#1e293b', strokeDashArray: 4 },
      tooltip: { theme: 'dark', shared: true, intersect: false,
        y: { formatter: (v: number) => '₹' + v.toLocaleString('en-IN') } },
      theme: { mode: 'dark' }
    });
    chart.render();
    return chart;
  }

  // ── Helpers ───────────────────────────────────────────────────────────────
  swpSummary(): string {
    if (!this.swpResult) return '';
    const m = this.swpResult.monthsLasted;
    if (m >= 600) return 'Corpus sustains indefinitely';
    const y = Math.floor(m / 12);
    const mo = m % 12;
    return y > 0 ? `${y} yr${y > 1 ? 's' : ''} ${mo > 0 ? mo + ' mo' : ''}`.trim()
                 : `${mo} months`;
  }

  xirrColor(): string {
    if (!this.xirrResult) return '';
    return this.xirrResult.xirr >= 12 ? '#4ADE80' : this.xirrResult.xirr >= 6 ? '#FACC15' : '#F87171';
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    Object.values(this.charts).forEach(c => c?.destroy());
  }
}
