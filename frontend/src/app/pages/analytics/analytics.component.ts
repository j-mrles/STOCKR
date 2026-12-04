import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import {
  RobinhoodService,
  RobinhoodTrade,
  RobinhoodPosition
} from '../../core/robinhood/robinhood.service';

@Component({
  selector: 'app-analytics',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './analytics.component.html',
  styleUrls: ['./analytics.component.scss']
})
export class AnalyticsComponent implements OnInit {
  private readonly robinhoodService = inject(RobinhoodService);

  readonly trades = signal<RobinhoodTrade[]>([]);
  readonly positions = signal<RobinhoodPosition[]>([]);
  readonly isLoading = signal(true);

  ngOnInit(): void {
    this.robinhoodService.getTradeHistory().subscribe({
      next: (t) => {
        this.trades.set(t);
        this.isLoading.set(false);
      },
      error: () => this.isLoading.set(false)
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
