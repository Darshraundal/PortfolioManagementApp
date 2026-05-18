import { Injectable } from '@angular/core';

// ── Result shapes ─────────────────────────────────────────────────────────────

export interface GrowthPoint { year: number; invested: number; total: number; }

export interface SipResult {
  invested: number;
  returns: number;
  total: number;
  growth: GrowthPoint[];
}

export interface LumpsumResult {
  invested: number;
  returns: number;
  total: number;
  growth: GrowthPoint[];
}

export interface StepUpResult {
  invested: number;
  returns: number;
  total: number;
  regularTotal: number;   // what plain SIP would have given
  growth: { year: number; stepUp: number; regular: number; investedStepUp: number }[];
}

export interface SwpResult {
  totalWithdrawn: number;
  remainingCorpus: number;
  monthsLasted: number;
  corpusDeplete: { month: number; corpus: number }[];
}

export interface GoalResult {
  monthlySip: number;
  totalInvestment: number;
  totalReturns: number;
  growth: GrowthPoint[];
}

export interface XirrResult {
  xirr: number;           // annualised rate as a percentage, e.g. 14.5
  converged: boolean;
}

// ── Service ───────────────────────────────────────────────────────────────────

@Injectable({ providedIn: 'root' })
export class CalculatorService {

  // ── SIP ──────────────────────────────────────────────────────────────────
  calculateSip(monthly: number, annualRate: number, years: number): SipResult {
    const r = annualRate / 12 / 100;
    const growth: GrowthPoint[] = [];

    for (let yr = 1; yr <= years; yr++) {
      const n = yr * 12;
      const total = r === 0 ? monthly * n : monthly * ((Math.pow(1 + r, n) - 1) / r) * (1 + r);
      growth.push({ year: yr, invested: monthly * n, total: Math.round(total) });
    }

    const last = growth[growth.length - 1];
    return {
      invested: last.invested,
      returns:  Math.round(last.total - last.invested),
      total:    last.total,
      growth
    };
  }

  // ── Lump Sum ─────────────────────────────────────────────────────────────
  calculateLumpsum(principal: number, annualRate: number, years: number): LumpsumResult {
    const r = annualRate / 100;
    const growth: GrowthPoint[] = [];

    for (let yr = 1; yr <= years; yr++) {
      const total = Math.round(principal * Math.pow(1 + r, yr));
      growth.push({ year: yr, invested: principal, total });
    }

    const last = growth[growth.length - 1];
    return { invested: principal, returns: last.total - principal, total: last.total, growth };
  }

  // ── Step-Up SIP ───────────────────────────────────────────────────────────
  calculateStepUpSip(monthly: number, stepUpPercent: number, annualRate: number, years: number): StepUpResult {
    const r = annualRate / 12 / 100;
    const growth: { year: number; stepUp: number; regular: number; investedStepUp: number }[] = [];

    let balance = 0;
    let totalInvested = 0;

    // regular SIP for comparison
    const regularResult = this.calculateSip(monthly, annualRate, years);

    for (let yr = 1; yr <= years; yr++) {
      const currentMonthly = monthly * Math.pow(1 + stepUpPercent / 100, yr - 1);
      for (let m = 0; m < 12; m++) {
        balance = balance * (1 + r) + currentMonthly;
        totalInvested += currentMonthly;
      }
      const regularPt = regularResult.growth.find(g => g.year === yr)!;
      growth.push({
        year: yr,
        stepUp: Math.round(balance),
        regular: regularPt.total,
        investedStepUp: Math.round(totalInvested)
      });
    }

    const last = growth[growth.length - 1];
    return {
      invested:     Math.round(totalInvested),
      returns:      Math.round(balance - totalInvested),
      total:        Math.round(balance),
      regularTotal: regularResult.total,
      growth
    };
  }

  // ── SWP ───────────────────────────────────────────────────────────────────
  calculateSwp(corpus: number, monthlyWithdrawal: number, annualRate: number): SwpResult {
    const r = annualRate / 12 / 100;
    const points: { month: number; corpus: number }[] = [];
    let balance = corpus;
    let month = 0;
    const maxMonths = 600; // 50-year cap to avoid infinite loop

    while (balance > 0 && month < maxMonths) {
      balance = balance * (1 + r) - monthlyWithdrawal;
      month++;
      if (month % 12 === 0 || balance <= 0) {
        points.push({ month, corpus: Math.max(0, Math.round(balance)) });
      }
    }

    const totalWithdrawn = Math.min(month * monthlyWithdrawal, corpus + (balance > 0 ? balance - corpus : 0));
    return {
      totalWithdrawn:  Math.round(Math.min(month * monthlyWithdrawal, corpus + Math.max(0, balance))),
      remainingCorpus: Math.max(0, Math.round(balance)),
      monthsLasted:    balance <= 0 ? month : maxMonths,
      corpusDeplete:   points
    };
  }

  // ── Goal Planner ─────────────────────────────────────────────────────────
  calculateGoalSip(targetAmount: number, annualRate: number, years: number): GoalResult {
    const r = annualRate / 12 / 100;
    const n = years * 12;
    const monthlySip = r === 0
      ? targetAmount / n
      : (targetAmount * r) / ((Math.pow(1 + r, n) - 1) * (1 + r));

    const sipResult = this.calculateSip(Math.round(monthlySip), annualRate, years);
    return {
      monthlySip:      Math.ceil(monthlySip),
      totalInvestment: Math.ceil(monthlySip) * n,
      totalReturns:    Math.round(targetAmount - Math.ceil(monthlySip) * n),
      growth:          sipResult.growth
    };
  }

  // ── XIRR — Newton-Raphson ─────────────────────────────────────────────────
  calculateXirr(cashflows: { date: Date; amount: number }[]): XirrResult {
    if (cashflows.length < 2) return { xirr: 0, converged: false };

    const t0 = cashflows[0].date.getTime();
    const days = cashflows.map(cf => (cf.date.getTime() - t0) / 86_400_000);
    const amounts = cashflows.map(cf => cf.amount);

    const f  = (r: number) => amounts.reduce((sum, a, i) => sum + a / Math.pow(1 + r, days[i] / 365), 0);
    const df = (r: number) => amounts.reduce((sum, a, i) => sum - a * (days[i] / 365) / Math.pow(1 + r, days[i] / 365 + 1), 0);

    let r = 0.1;
    for (let iter = 0; iter < 100; iter++) {
      const fr = f(r);
      const dfr = df(r);
      if (Math.abs(dfr) < 1e-12) break;
      const rNew = r - fr / dfr;
      if (Math.abs(rNew - r) < 1e-8) {
        return { xirr: Math.round(rNew * 10000) / 100, converged: true };
      }
      r = rNew;
      if (r <= -1) r = -0.9; // prevent division issues
    }
    return { xirr: Math.round(r * 10000) / 100, converged: false };
  }
}
