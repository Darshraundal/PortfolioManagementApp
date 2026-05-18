import { Component } from '@angular/core';
import { AuthService } from '../../core/services/auth.service';

interface NavItem { label: string; icon: string; route: string; proOnly?: boolean; }

@Component({
  selector: 'app-shell',
  standalone: false,
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss'
})
export class ShellComponent {
  navItems: NavItem[] = [
    { label: 'Dashboard',        icon: 'dashboard',              route: '/dashboard' },
    { label: 'My Portfolio',     icon: 'account_balance_wallet', route: '/portfolio' },
    { label: 'Calculators',      icon: 'calculate',              route: '/calculators' },
    { label: 'Overlap Analysis', icon: 'compare_arrows',         route: '/overlap-analysis', proOnly: true },
    { label: 'AI Insights',      icon: 'auto_awesome',           route: '/ai-insights',      proOnly: true },
    { label: 'Subscription',     icon: 'workspace_premium',      route: '/subscription' },
  ];

  constructor(public authService: AuthService) {}

  logout(): void { this.authService.logout(); }
}
