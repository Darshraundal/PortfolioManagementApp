import { Component, OnInit } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { InvestmentService } from '../../core/services/investment.service';
import { Investment } from '../../core/models/investment.model';
import { InvestmentDialogComponent } from './investment-dialog/investment-dialog.component';
import { CasImportDialogComponent } from './cas-import-dialog/cas-import-dialog.component';

@Component({
  selector: 'app-portfolio',
  standalone: false,
  templateUrl: './portfolio.component.html',
  styleUrl: './portfolio.component.scss'
})
export class PortfolioComponent implements OnInit {
  investments: Investment[] = [];
  isLoading = true;
  displayedColumns = ['fundName', 'amountInvested', 'quantity', 'currentValue', 'roi', 'purchaseDate', 'actions'];
  withdrawnColumns = ['fundName', 'amountInvested', 'purchaseDate'];
  withdrawnExpanded = false;

  get activeInvestments(): Investment[] {
    return this.investments.filter(i => i.quantity == null || Number(i.quantity) !== 0);
  }

  get withdrawnInvestments(): Investment[] {
    return this.investments.filter(i => i.quantity != null && Number(i.quantity) === 0);
  }

  constructor(
    private investmentService: InvestmentService,
    private dialog: MatDialog,
    private snackBar: MatSnackBar
  ) {}

  ngOnInit(): void {
    this.loadInvestments();
  }

  loadInvestments(): void {
    this.isLoading = true;
    this.investmentService.getAll().subscribe({
      next: (data) => { this.investments = data; this.isLoading = false; },
      error: () => { this.isLoading = false; }
    });
  }

  openAddDialog(): void {
    const ref = this.dialog.open(InvestmentDialogComponent, {
      width: '560px',
      data: { investment: null }
    });

    ref.afterClosed().subscribe(result => {
      if (result) this.createInvestment(result);
    });
  }

  openEditDialog(investment: Investment): void {
    const ref = this.dialog.open(InvestmentDialogComponent, {
      width: '560px',
      data: { investment }
    });

    ref.afterClosed().subscribe(result => {
      if (result) this.updateInvestment(investment.id, result);
    });
  }

  confirmDelete(investment: Investment): void {
    if (!confirm(`Delete "${investment.fundName}"? This cannot be undone.`)) return;
    this.investmentService.delete(investment.id).subscribe({
      next: () => {
        this.investments = this.investments.filter(i => i.id !== investment.id);
        this.snackBar.open('Investment deleted.', 'OK', { duration: 3000 });
      }
    });
  }

  openCasImport(): void {
    const ref = this.dialog.open(CasImportDialogComponent, { width: '500px' });

    ref.afterClosed().subscribe(result => {
      if (result) {
        this.snackBar.open(result.message, 'OK', { duration: 5000 });
        if (result.imported > 0) this.loadInvestments();
      }
    });
  }

  private createInvestment(data: any): void {
    this.investmentService.create(data).subscribe({
      next: (inv) => {
        this.investments = [inv, ...this.investments];
        this.snackBar.open('Investment added!', 'OK', { duration: 3000 });
      }
    });
  }

  private updateInvestment(id: number, data: any): void {
    this.investmentService.update(id, data).subscribe({
      next: (updated) => {
        this.investments = this.investments.map(i => i.id === id ? updated : i);
        this.snackBar.open('Investment updated!', 'OK', { duration: 3000 });
      }
    });
  }

  getTotalInvested(): number {
    return this.activeInvestments.reduce((sum, i) => sum + Number(i.amountInvested), 0);
  }

  getTotalCurrentValue(): number | null {
    const withValue = this.activeInvestments.filter(i => i.currentValue != null);
    if (withValue.length === 0) return null;
    return withValue.reduce((sum, i) => sum + Number(i.currentValue), 0);
  }

  getTotalGain(): number | null {
    const withGain = this.activeInvestments.filter(i => i.gain != null);
    if (withGain.length === 0) return null;
    return withGain.reduce((sum, i) => sum + Number(i.gain), 0);
  }
}
