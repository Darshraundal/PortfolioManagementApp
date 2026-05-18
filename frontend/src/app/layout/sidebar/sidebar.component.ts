import { Component } from '@angular/core';
import { AuthService } from '../../core/services/auth.service';

interface NavItem {
  label: string;
  icon: string;
  route: string;
  proOnly?: boolean;
}

@Component({
  selector: 'app-sidebar',
  standalone: false,
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.scss'
})
export class SidebarComponent {
  navItems: NavItem[] = [
    { label: 'Dashboard', icon: 'dashboard', route: '/dashboard' },
    { label: 'My Portfolio', icon: 'account_balance_wallet', route: '/portfolio' },
    { label: 'MF Calculators', icon: 'calculate', route: '/calculators' },
    { label: 'Overlap Analysis', icon: 'search', route: '/overlap-analysis', proOnly: true },
    { label: 'AI Insights', icon: 'auto_awesome', route: '/ai-insights', proOnly: true },
    { label: 'Subscription', icon: 'workspace_premium', route: '/subscription' }
  ];

  constructor(public authService: AuthService) {}
}
