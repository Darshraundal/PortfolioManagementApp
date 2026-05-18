import { Component, Inject, OnInit, OnDestroy } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MatDialogRef, MAT_DIALOG_DATA } from '@angular/material/dialog';
import { Subject } from 'rxjs';
import { debounceTime, distinctUntilChanged, switchMap, takeUntil } from 'rxjs/operators';
import { Investment } from '../../../core/models/investment.model';
import { MfSchemeService, MfScheme } from '../../../core/services/mf-scheme.service';

export interface DialogData {
  investment: Investment | null;
}

@Component({
  selector: 'app-investment-dialog',
  standalone: false,
  templateUrl: './investment-dialog.component.html',
  styleUrl: './investment-dialog.component.scss'
})
export class InvestmentDialogComponent implements OnInit, OnDestroy {
  form: FormGroup;
  isEdit: boolean;
  assetTypes = ['MF', 'STOCK', 'ETF'];

  // Autocomplete state
  mfSuggestions: MfScheme[] = [];
  isSearching = false;

  // Import state
  schemeCount = 0;
  isFullyLoaded = false;
  isImporting = false;

  private destroy$ = new Subject<void>();

  constructor(
    private fb: FormBuilder,
    private dialogRef: MatDialogRef<InvestmentDialogComponent>,
    private mfSchemeService: MfSchemeService,
    @Inject(MAT_DIALOG_DATA) public data: DialogData
  ) {
    this.isEdit = !!data.investment;
    this.form = this.fb.group({
      fundName:       ['', [Validators.required, Validators.maxLength(255)]],
      schemeCode:     [''],
      assetType:      ['MF', Validators.required],
      amountInvested: [null, [Validators.required, Validators.min(1)]],
      quantity:       [null],
      purchaseDate:   [null, Validators.required],
      withdrawalDate: [null],
      isin:           [''],
      notes:          ['']
    });
  }

  ngOnInit(): void {
    if (this.isEdit && this.data.investment) {
      const inv = this.data.investment;
      this.form.patchValue({
        fundName:       inv.fundName,
        schemeCode:     inv.schemeCode ?? '',
        assetType:      inv.assetType,
        amountInvested: inv.amountInvested,
        quantity:       inv.quantity,
        purchaseDate:   new Date(inv.purchaseDate),
        withdrawalDate: inv.withdrawalDate ? new Date(inv.withdrawalDate) : null,
        isin:           inv.isin ?? '',
        notes:          inv.notes ?? ''
      });
    }

    // Check how many MF names are in the local DB
    this.mfSchemeService.getStatus().pipe(takeUntil(this.destroy$)).subscribe(status => {
      this.schemeCount = status.count;
      this.isFullyLoaded = status.isFullyLoaded;
    });

    // Live fund search
    this.form.get('fundName')!.valueChanges.pipe(
      debounceTime(300),
      distinctUntilChanged(),
      switchMap(query => {
        if (this.form.get('assetType')?.value !== 'MF' || !query || query.length < 2) {
          this.mfSuggestions = [];
          return [];
        }
        this.isSearching = true;
        return this.mfSchemeService.search(query);
      }),
      takeUntil(this.destroy$)
    ).subscribe(results => {
      this.mfSuggestions = results;
      this.isSearching = false;
    });

    // Clear suggestions when switching away from MF
    this.form.get('assetType')!.valueChanges.pipe(takeUntil(this.destroy$)).subscribe(() => {
      this.mfSuggestions = [];
    });
  }

  importAllNames(): void {
    this.isImporting = true;
    this.mfSchemeService.importAll().pipe(takeUntil(this.destroy$)).subscribe({
      next: (res) => {
        this.schemeCount = res.total;
        this.isFullyLoaded = true;
        this.isImporting = false;
      },
      error: () => { this.isImporting = false; }
    });
  }

  selectScheme(scheme: MfScheme): void {
    this.form.patchValue({
      fundName:   scheme.schemeName,
      schemeCode: scheme.schemeCode,
      isin:       scheme.schemeCode
    });
    this.mfSuggestions = [];
  }

  get isMf(): boolean {
    return this.form.get('assetType')?.value === 'MF';
  }

  get isWithdrawn(): boolean {
    return Number(this.form.get('quantity')?.value) === 0;
  }

  private formatDate(d: Date): string {
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }

  save(): void {
    if (this.form.invalid) return;
    const val = this.form.value;
    this.dialogRef.close({
      fundName:       val.fundName.trim(),
      schemeCode:     val.schemeCode?.trim() || null,
      assetType:      val.assetType,
      amountInvested: val.amountInvested,
      quantity:       val.quantity ?? null,
      purchaseDate:   this.formatDate(val.purchaseDate),
      withdrawalDate: val.withdrawalDate ? this.formatDate(val.withdrawalDate) : null,
      isin:           val.isin?.trim() || null,
      notes:          val.notes?.trim() || null
    });
  }

  cancel(): void { this.dialogRef.close(null); }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
