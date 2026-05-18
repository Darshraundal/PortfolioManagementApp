import { Component, ElementRef, ViewChild } from '@angular/core';
import { MatDialogRef } from '@angular/material/dialog';
import { InvestmentService } from '../../../core/services/investment.service';

@Component({
  selector: 'app-cas-import-dialog',
  standalone: false,
  templateUrl: './cas-import-dialog.component.html',
  styleUrl: './cas-import-dialog.component.scss'
})
export class CasImportDialogComponent {
  @ViewChild('fileInput') fileInput!: ElementRef<HTMLInputElement>;

  selectedFile: File | null = null;
  password = '';
  showPassword = false;
  isImporting = false;
  error = '';

  constructor(
    private dialogRef: MatDialogRef<CasImportDialogComponent>,
    private investmentService: InvestmentService
  ) {}

  triggerFilePicker(): void {
    this.fileInput.nativeElement.click();
  }

  onFileSelected(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) {
      this.selectedFile = file;
      this.error = '';
    }
  }

  import(): void {
    if (!this.selectedFile || this.isImporting) return;
    this.isImporting = true;
    this.error = '';

    this.investmentService.importCas(this.selectedFile, this.password.trim()).subscribe({
      next: (res) => this.dialogRef.close(res),
      error: (err) => {
        this.isImporting = false;
        this.error =
          err?.error?.detail ??
          err?.error?.message ??
          err?.error?.error ??
          'Import failed. Please check the PDF password and try again.';
      }
    });
  }

  cancel(): void {
    this.dialogRef.close(null);
  }
}
