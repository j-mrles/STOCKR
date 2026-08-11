import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { interval, Subscription } from 'rxjs';
import { ActivatedRoute } from '@angular/router';
import {
  RobinhoodService,
  RobinhoodPortfolio,
  RobinhoodPosition,
  RobinhoodOrder
} from '../../core/robinhood/robinhood.service';

@Component({
  selector: 'app-portfolio',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './portfolio.component.html',
  styleUrls: ['./portfolio.component.scss']
})
export class PortfolioComponent implements OnInit, OnDestroy {
  private readonly robinhoodService = inject(RobinhoodService);
  private readonly route = inject(ActivatedRoute);
  private refreshSub?: Subscription;

  readonly portfolio = signal<RobinhoodPortfolio | null>(null);
  readonly positions = signal<RobinhoodPosition[]>([]);
  readonly orders = signal<RobinhoodOrder[]>([]);
  readonly isLoading = signal(true);
  readonly error = signal<string | null>(null);
  readonly sortField = signal<string>('totalValue');
  readonly sortDir = signal<'asc' | 'desc'>('desc');
  readonly isRobinhoodConnected = signal(false);
  readonly connectionMessage = signal<string | null>(null);

  ngOnInit(): void {
    // Check for OAuth callback result
    this.route.queryParams.subscribe(params => {
      if (params['robinhood'] === 'connected') {
        this.connectionMessage.set('Robinhood connected successfully!');
        setTimeout(() => this.connectionMessage.set(null), 5000);
      } else if (params['robinhood'] === 'failed') {
        this.connectionMessage.set('Failed to connect Robinhood. Please try again.');
        setTimeout(() => this.connectionMessage.set(null), 5000);
      }
    });

    // Check connection status, then load data
    this.robinhoodService.getAuthStatus().subscribe({
      next: (status) => {
        this.isRobinhoodConnected.set(status.connected);
        if (status.connected) {
          this.loadData();
          this.refreshSub = interval(30000).subscribe(() => this.loadData());
        } else {
          this.isLoading.set(false);
        }
      },
      error: () => {
        // If status check fails, try loading data anyway (env var token may be set)
        this.loadData();
        this.refreshSub = interval(30000).subscribe(() => this.loadData());
      }
    });
  }

  connectRobinhood(): void {
    this.robinhoodService.getLoginUrl().subscribe({
      next: (response) => { window.location.href = response.url; },
      error: (err) => console.error('Failed to get login URL:', err)
    });
  }

  ngOnDestroy(): void {
    this.refreshSub?.unsubscribe();
  }

  private loadData(): void {
    this.robinhoodService.getPortfolio().subscribe({
      next: (p) => this.portfolio.set(p),
      error: (err) => console.error('Portfolio error:', err)
    });

    this.robinhoodService.getPositions().subscribe({
      next: (pos) => {
        this.positions.set(pos);
        this.isLoading.set(false);
      },
      error: (err) => {
        this.error.set('Failed to load positions');
        this.isLoading.set(false);
      }
    });

    this.robinhoodService.getOrders().subscribe({
      next: (o) => this.orders.set(o.filter(order =>
        order.status === 'queued' || order.status === 'confirmed' || order.status === 'partially_filled'
      )),
      error: (err) => console.error('Orders error:', err)
    });
  }

  sortBy(field: string): void {
    if (this.sortField() === field) {
      this.sortDir.set(this.sortDir() === 'asc' ? 'desc' : 'asc');
    } else {
      this.sortField.set(field);
      this.sortDir.set('desc');
    }
  }

  sortedPositions(): RobinhoodPosition[] {
    const field = this.sortField() as keyof RobinhoodPosition;
    const dir = this.sortDir();
    return [...this.positions()].sort((a, b) => {
      const aVal = a[field] as number;
      const bVal = b[field] as number;
      return dir === 'asc' ? aVal - bVal : bVal - aVal;
    });
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  formatPercent(value: number): string {
    return (value >= 0 ? '+' : '') + value.toFixed(2) + '%';
  }
}
