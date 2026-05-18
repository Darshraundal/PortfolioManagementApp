import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { StatCardComponent } from './components/stat-card/stat-card.component';
import { PageHeaderComponent } from './components/page-header/page-header.component';
import { EmptyStateComponent } from './components/empty-state/empty-state.component';
import { IndianCurrencyPipe } from './pipes/indian-currency.pipe';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

@NgModule({
  declarations: [
    StatCardComponent,
    PageHeaderComponent,
    EmptyStateComponent,
    IndianCurrencyPipe
  ],
  imports: [CommonModule, RouterModule, MatIconModule, MatProgressSpinnerModule],
  exports: [
    StatCardComponent,
    PageHeaderComponent,
    EmptyStateComponent,
    IndianCurrencyPipe,
    CommonModule
  ]
})
export class SharedModule {}
