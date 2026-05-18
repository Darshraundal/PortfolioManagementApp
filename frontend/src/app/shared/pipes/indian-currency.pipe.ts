import { Pipe, PipeTransform } from '@angular/core';

@Pipe({ name: 'indianCurrency', standalone: false })
export class IndianCurrencyPipe implements PipeTransform {
  transform(value: number | null | undefined): string {
    if (value == null) return '₹0';
    return '₹' + value.toLocaleString('en-IN', { maximumFractionDigits: 0 });
  }
}
