import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-stat-card',
  standalone: false,
  templateUrl: './stat-card.component.html',
  styleUrl: './stat-card.component.scss'
})
export class StatCardComponent {
  @Input() icon = '';
  @Input() label = '';
  @Input() value = '';
  @Input() color = '#1565C0';
  @Input() link: string | null = null;
}
