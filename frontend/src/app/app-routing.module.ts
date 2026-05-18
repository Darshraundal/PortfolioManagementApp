import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { ShellComponent } from './layout/shell/shell.component';
import { AuthGuard } from './core/guards/auth.guard';

const routes: Routes = [
  {
    path: 'auth',
    loadChildren: () => import('./features/auth/auth.module').then(m => m.AuthModule)
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [AuthGuard],
    children: [
      {
        path: 'dashboard',
        loadChildren: () => import('./features/dashboard/dashboard.module').then(m => m.DashboardModule)
      },
      {
        path: 'portfolio',
        loadChildren: () => import('./features/portfolio/portfolio.module').then(m => m.PortfolioModule)
      },
      {
        path: 'calculators',
        loadChildren: () => import('./features/calculators/calculators.module').then(m => m.CalculatorsModule)
      },
      {
        path: 'overlap-analysis',
        loadChildren: () => import('./features/overlap-analysis/overlap-analysis.module').then(m => m.OverlapAnalysisModule)
      },
      {
        path: 'ai-insights',
        loadChildren: () => import('./features/ai-insights/ai-insights.module').then(m => m.AiInsightsModule)
      },
      {
        path: 'subscription',
        loadChildren: () => import('./features/subscription/subscription.module').then(m => m.SubscriptionModule)
      },
      {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full'
      }
    ]
  },
  {
    path: '**',
    redirectTo: 'dashboard'
  }
];

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule {}
