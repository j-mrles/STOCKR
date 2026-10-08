import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { interval, Subscription } from 'rxjs';
import { StockService } from '../../core/stocks/stock.service';
import { WatchlistService } from '../../core/watchlist/watchlist.service';
import { RobinhoodService, RobinhoodPortfolio } from '../../core/robinhood/robinhood.service';

interface TrendSnapshot {
  symbol: string;
  company: string;
  sentiment: 'Bullish' | 'Neutral' | 'Bearish';
  score: number;
  change24h: number;
  currentPrice?: number;
  priceChangePercent?: number;
}

@Component({
  standalone: true,
  selector: 'app-home',
  imports: [CommonModule],
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class HomeComponent implements OnInit, OnDestroy {
  private readonly stockService = inject(StockService);
  private readonly watchlistService = inject(WatchlistService);
  private readonly robinhoodService = inject(RobinhoodService);
  readonly accountData = signal<RobinhoodPortfolio | null>(null);
  private refreshSubscription?: Subscription;

  readonly isModalOpen = signal(false);
  readonly modalSearchQuery = signal('');
  readonly modalSearchResults = signal<string[]>([]);

  readonly sentimentPalette: Record<TrendSnapshot['sentiment'], string> = {
    Bullish: 'var(--color-accent)',
    Neutral: '#bfbfbf',
    Bearish: '#ff6a8a'
  };

  private readonly availableStocks = [
    'AAPL', 'MSFT', 'GOOGL', 'AMZN', 'NVDA', 'TSLA', 'META', 'BRK.B', 'UNH', 'JNJ',
    'V', 'WMT', 'PG', 'JPM', 'MA', 'DIS', 'HD', 'PYPL', 'BAC', 'CMCSA',
    'NFLX', 'ADBE', 'INTC', 'PFE', 'KO', 'NKE', 'XOM', 'CSCO', 'TMO', 'COST',
    'AVGO', 'PEP', 'TMUS', 'ABBV', 'DHR', 'ABT', 'MRK', 'MCD', 'ACN', 'CRM'
  ];

  readonly highlightStats = [
    { label: 'Trending Sentiment', value: '+12.4%', meta: 'Across watchlist today' },
    { label: 'Articles Ingested', value: '248', meta: 'Past 24 hours' },
    { label: 'AI Confidence', value: '91%', meta: 'Weighted ensemble score' }
  ];

  readonly trendSnapshots = signal<TrendSnapshot[]>([]);

  ngOnInit(): void {
    this.loadWatchlist();

    this.refreshSubscription = interval(15000).subscribe(() => {
      this.loadStockPrices();
    });

    this.robinhoodService.getPortfolio().subscribe({
      next: (p) => this.accountData.set(p),
      error: (err) => console.error('Account data error:', err)
    });
  }

  ngOnDestroy(): void {
    this.refreshSubscription?.unsubscribe();
  }

  private loadWatchlist(): void {
    this.watchlistService.getSymbols().subscribe({
      next: (symbols) => {
        const snapshots: TrendSnapshot[] = symbols.map(symbol => ({
          symbol,
          company: `${symbol} Inc.`,
          sentiment: 'Neutral' as const,
          score: 0.5,
          change24h: 0
        }));
        this.trendSnapshots.set(snapshots);
        if (snapshots.length > 0) this.loadStockPrices();
      },
      error: (err) => console.error('Failed to load watchlist:', err)
    });
  }

  private loadStockPrices(): void {
    const symbols = this.trendSnapshots().map(t => t.symbol);
    if (symbols.length === 0) return;

    this.stockService.getMultipleQuotes(symbols).subscribe({
      next: (prices) => {
        const updatedSnapshots = this.trendSnapshots().map(snapshot => {
          const price = prices.find(p => p.symbol === snapshot.symbol);
          if (price) {
            return {
              ...snapshot,
              currentPrice: price.currentPrice,
              priceChangePercent: ((price.currentPrice - price.previousClose) / price.previousClose) * 100
            };
          }
          return snapshot;
        });
        this.trendSnapshots.set(updatedSnapshots);
      },
      error: (err) => console.error('Failed to load stock prices:', err)
    });
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  formatPercent(value: number): string {
    return (value >= 0 ? '+' : '') + value.toFixed(2) + '%';
  }

  openConfigureModal(): void { this.isModalOpen.set(true); }

  closeModal(): void {
    this.isModalOpen.set(false);
    this.modalSearchQuery.set('');
    this.modalSearchResults.set([]);
  }

  onModalSearchInput(value: string): void {
    this.modalSearchQuery.set(value);
    if (!value || value.length < 1) {
      this.modalSearchResults.set([]);
      return;
    }
    const query = value.toUpperCase();
    const matches = this.availableStocks.filter(s => s.includes(query)).slice(0, 10);
    this.modalSearchResults.set(matches);
  }

  addStockToWatchlist(symbol: string): void {
    const exists = this.trendSnapshots().some(t => t.symbol === symbol);
    if (exists) return;

    this.watchlistService.addSymbol(symbol).subscribe({
      next: () => {
        const newStock: TrendSnapshot = {
          symbol,
          company: `${symbol} Inc.`,
          sentiment: 'Neutral',
          score: 0.5,
          change24h: 0
        };
        this.trendSnapshots.update(stocks => [...stocks, newStock]);
        this.loadStockPrices();
      },
      error: (err) => console.error('Failed to add stock:', err)
    });

    this.modalSearchQuery.set('');
    this.modalSearchResults.set([]);
  }

  removeFromWatchlist(symbol: string): void {
    this.watchlistService.removeSymbol(symbol).subscribe({
      next: () => {
        this.trendSnapshots.update(stocks => stocks.filter(s => s.symbol !== symbol));
      },
      error: (err) => console.error('Failed to remove stock:', err)
    });
  }
}
