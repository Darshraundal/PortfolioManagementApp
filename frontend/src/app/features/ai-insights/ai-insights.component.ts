import { Component, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { AiInsightsService, AiInsightResult, AiUsage } from '../../core/services/ai-insights.service';
import { AuthService } from '../../core/services/auth.service';

interface InsightCard {
  type: string;
  icon: string;
  title: string;
  description: string;
  isLoading: boolean;
  result: AiInsightResult | null;
  error: string | null;
}

@Component({
  selector: 'app-ai-insights',
  standalone: false,
  templateUrl: './ai-insights.component.html',
  styleUrl: './ai-insights.component.scss'
})
export class AiInsightsComponent implements OnInit {
  isPro: boolean;
  usage: AiUsage | null = null;

  cards: InsightCard[] = [
    {
      type: 'portfolio_summary',
      icon: 'assessment',
      title: 'Portfolio Summary',
      description: 'A concise overview of your portfolio composition, asset mix, and notable patterns.',
      isLoading: false,
      result: null,
      error: null
    },
    {
      type: 'diversification_tip',
      icon: 'hub',
      title: 'Diversification Analysis',
      description: 'How well your portfolio is spread across asset types and holdings — with concentration risks.',
      isLoading: false,
      result: null,
      error: null
    },
    {
      type: 'overlap_commentary',
      icon: 'join_inner',
      title: 'Overlap Commentary',
      description: 'Potential stock overlap risk within your mutual fund holdings based on fund categories.',
      isLoading: false,
      result: null,
      error: null
    }
  ];

  constructor(
    private aiService: AiInsightsService,
    public authService: AuthService,
    private router: Router
  ) {
    this.isPro = this.authService.isPro();
  }

  ngOnInit(): void {
    if (this.isPro) {
      this.aiService.getUsage().subscribe(u => (this.usage = u));
    }
  }

  generate(card: InsightCard): void {
    if (card.isLoading || this.limitReached) return;
    card.isLoading = true;
    card.error = null;

    this.aiService.generate(card.type).subscribe({
      next: (result) => {
        card.result = result;
        card.isLoading = false;
        if (this.usage) this.usage.used = result.usageUsed;
      },
      error: (err) => {
        card.error = err.error?.message ?? 'Failed to generate insight. Please try again.';
        card.isLoading = false;
      }
    });
  }

  upgradeNow(): void {
    this.router.navigate(['/subscription']);
  }

  get usagePercent(): number {
    if (!this.usage) return 0;
    return Math.round((this.usage.used / this.usage.limit) * 100);
  }

  get limitReached(): boolean {
    return !!this.usage && this.usage.used >= this.usage.limit;
  }
}
