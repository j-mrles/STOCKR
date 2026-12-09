import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import {
  RobinhoodService,
  RobinhoodTrade,
  RobinhoodPosition
} from '../../core/robinhood/robinhood.service';
import {
  HorizonPerformance,
  PerformanceReport,
  RecommendationsService
} from '../../core/recommendations/recommendations.service';

@Component({
  selector: 'app-analytics',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './analytics.component.html',
  styleUrls: ['./analytics.component.scss']
})
export class AnalyticsComponent implements OnInit {
  private readonly robinhoodService = inject(RobinhoodService);
  private readonly recommendationsService = inject(RecommendationsService);

  readonly trades = signal<RobinhoodTrade[]>([]);
  readonly positions = signal<RobinhoodPosition[]>([]);
  readonly isLoading = signal(true);
  readonly performance = signal<PerformanceReport | null>(null);
  readonly performanceError = signal(false);

  ngOnInit(): void {
    this.robinhoodService.getTradeHistory().subscribe({
      next: (t) => {
        this.trades.set(t);
        this.isLoading.set(false);
      },
      error: () => this.isLoading.set(false)
    });

    this.recommendationsService.getPerformance().subscribe({
      next: (r) => this.performance.set(r),
      error: () => this.performanceError.set(true)
    });

    this.robinhoodService.getPositions().subscribe({
      next: (p) => this.positions.set(p),
      error: () => {}
    });
  }

  totalPortfolioValue(): number {
    return this.positions().reduce((sum, p) => sum + p.totalValue, 0);
  }

  allocationPercent(position: RobinhoodPosition): number {
    const total = this.totalPortfolioValue();
    return total > 0 ? (position.totalValue / total) * 100 : 0;
  }

  sortedByAllocation(): RobinhoodPosition[] {
    return [...this.positions()].sort((a, b) => b.totalValue - a.totalValue);
  }

  horizonLabel(h: HorizonPerformance): string {
    return h.tradingDays === 1 ? 'After 1 day' : `After ${h.tradingDays} days`;
  }

  /** Fraction (0.012) -> signed percent ("+1.2%"). */
  formatExcess(value: number | null): string {
    if (value === null || value === undefined) return '—';
    const pct = value * 100;
    return `${pct > 0 ? '+' : ''}${pct.toFixed(1)}%`;
  }

  formatRate(value: number | null, count: number): string {
    if (value === null || value === undefined || count === 0) return '—';
    return `${Math.round(value * 100)}% of ${count}`;
  }

  /** Plain-language read of a rank correlation between a score and later returns. */
  describeCorrelation(value: number | null): string {
    if (value === null || value === undefined) return 'Not enough data';
    if (value >= 0.1) return 'Higher scores did better';
    if (value >= 0.03) return 'Slight edge';
    if (value > -0.03) return 'No measurable edge';
    return 'Higher scores did worse';
  }

  hasAnySamples(report: PerformanceReport): boolean {
    return report.horizons.some((h) => h.samples > 0);
  }

  sentimentFor(h: HorizonPerformance, model: string) {
    return h.sentiment.find((s) => s.model === model) ?? null;
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  formatDate(date: string): string {
    if (!date) return '';
    try {
      return new Date(date).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
    } catch { return date; }
  }
}
