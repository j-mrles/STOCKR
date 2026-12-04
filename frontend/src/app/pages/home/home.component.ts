import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, ElementRef, HostListener, inject, OnDestroy, OnInit, signal, ViewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { filter, interval, Subscription } from 'rxjs';
import { StockService } from '../../core/stocks/stock.service';
import { WatchlistService } from '../../core/watchlist/watchlist.service';
import { RobinhoodService, RobinhoodPortfolio } from '../../core/robinhood/robinhood.service';
import { RecommendationsService } from '../../core/recommendations/recommendations.service';
import { NewsService, NewsArticle } from '../../core/news/news.service';
import { StockChartComponent, ChartStock } from '../../shared/stock-chart/stock-chart.component';
import { SignalDeckComponent } from '../../shared/signal-deck/signal-deck.component';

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
  imports: [CommonModule, RouterLink, StockChartComponent, SignalDeckComponent],
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class HomeComponent implements OnInit, OnDestroy {
  private readonly stockService = inject(StockService);
  private readonly watchlistService = inject(WatchlistService);
  private readonly robinhoodService = inject(RobinhoodService);
  private readonly recommendationsService = inject(RecommendationsService);
  private readonly newsService = inject(NewsService);
  readonly accountData = signal<RobinhoodPortfolio | null>(null);
  private refreshSubscription?: Subscription;

  /** True when a non-expired signal exists at load. Set once, never recomputed, so outcome panels and Done stay visible (D-04). */
  readonly showDeck = signal(false);

  readonly isModalOpen = signal(false);
  readonly modalSearchQuery = signal('');
  readonly modalSearchResults = signal<string[]>([]);
  /** Non-empty query with zero results: the modal shows a single status row. */
  readonly modalSearchNoMatch = computed(
    () => this.modalSearchQuery().trim().length > 0 && this.modalSearchResults().length === 0
  );

  /** Up to 3 latest articles; stays empty (block hidden) when the news call fails. */
  readonly latestNews = signal<NewsArticle[]>([]);

  @ViewChild('configureBtn') private configureBtn?: ElementRef<HTMLButtonElement>;

  /** Moves focus into the dialog as soon as the Close button is rendered. */
  @ViewChild('modalClose') set modalClose(ref: ElementRef<HTMLButtonElement> | undefined) {
    ref?.nativeElement.focus();
  }

  private readonly stockDirectory: { symbol: string; name: string }[] = [
    { symbol: 'AAPL', name: 'Apple' },
    { symbol: 'MSFT', name: 'Microsoft' },
    { symbol: 'GOOGL', name: 'Alphabet Google' },
    { symbol: 'AMZN', name: 'Amazon' },
    { symbol: 'NVDA', name: 'NVIDIA' },
    { symbol: 'TSLA', name: 'Tesla' },
    { symbol: 'META', name: 'Meta Platforms Facebook' },
    { symbol: 'BRK.B', name: 'Berkshire Hathaway' },
    { symbol: 'UNH', name: 'UnitedHealth Group' },
    { symbol: 'JNJ', name: 'Johnson & Johnson' },
    { symbol: 'V', name: 'Visa' },
    { symbol: 'WMT', name: 'Walmart' },
    { symbol: 'PG', name: 'Procter & Gamble' },
    { symbol: 'JPM', name: 'JPMorgan Chase' },
    { symbol: 'MA', name: 'Mastercard' },
    { symbol: 'DIS', name: 'Disney' },
    { symbol: 'HD', name: 'Home Depot' },
    { symbol: 'PYPL', name: 'PayPal' },
    { symbol: 'BAC', name: 'Bank of America' },
    { symbol: 'CMCSA', name: 'Comcast' },
    { symbol: 'NFLX', name: 'Netflix' },
    { symbol: 'ADBE', name: 'Adobe' },
    { symbol: 'INTC', name: 'Intel' },
    { symbol: 'PFE', name: 'Pfizer' },
    { symbol: 'KO', name: 'Coca-Cola' },
    { symbol: 'NKE', name: 'Nike' },
    { symbol: 'XOM', name: 'ExxonMobil' },
    { symbol: 'CSCO', name: 'Cisco' },
    { symbol: 'TMO', name: 'Thermo Fisher Scientific' },
    { symbol: 'COST', name: 'Costco' },
    { symbol: 'AVGO', name: 'Broadcom' },
    { symbol: 'PEP', name: 'PepsiCo' },
    { symbol: 'TMUS', name: 'T-Mobile' },
    { symbol: 'ABBV', name: 'AbbVie' },
    { symbol: 'DHR', name: 'Danaher' },
    { symbol: 'ABT', name: 'Abbott Laboratories' },
    { symbol: 'MRK', name: 'Merck' },
    { symbol: 'MCD', name: "McDonald's" },
    { symbol: 'ACN', name: 'Accenture' },
    { symbol: 'CRM', name: 'Salesforce' },
    { symbol: 'AMD', name: 'Advanced Micro Devices' },
    { symbol: 'QCOM', name: 'Qualcomm' },
    { symbol: 'TXN', name: 'Texas Instruments' },
    { symbol: 'HON', name: 'Honeywell' },
    { symbol: 'AMGN', name: 'Amgen' },
    { symbol: 'IBM', name: 'IBM' },
    { symbol: 'GE', name: 'GE Aerospace' },
    { symbol: 'CAT', name: 'Caterpillar' },
    { symbol: 'BA', name: 'Boeing' },
    { symbol: 'GS', name: 'Goldman Sachs' },
    { symbol: 'MS', name: 'Morgan Stanley' },
    { symbol: 'BLK', name: 'BlackRock' },
    { symbol: 'SPGI', name: 'S&P Global' },
    { symbol: 'SCHW', name: 'Charles Schwab' },
    { symbol: 'AXP', name: 'American Express' },
    { symbol: 'CVX', name: 'Chevron' },
    { symbol: 'COP', name: 'ConocoPhillips' },
    { symbol: 'SLB', name: 'SLB Schlumberger' },
    { symbol: 'LLY', name: 'Eli Lilly' },
    { symbol: 'BMY', name: 'Bristol-Myers Squibb' },
    { symbol: 'GILD', name: 'Gilead Sciences' },
    { symbol: 'REGN', name: 'Regeneron' },
    { symbol: 'VRTX', name: 'Vertex Pharmaceuticals' },
    { symbol: 'MRNA', name: 'Moderna' },
    { symbol: 'ZTS', name: 'Zoetis' },
    { symbol: 'CVS', name: 'CVS Health' },
    { symbol: 'CI', name: 'Cigna' },
    { symbol: 'HUM', name: 'Humana' },
    { symbol: 'UBER', name: 'Uber' },
    { symbol: 'LYFT', name: 'Lyft' },
    { symbol: 'ABNB', name: 'Airbnb' },
    { symbol: 'SNAP', name: 'Snap' },
    { symbol: 'PINS', name: 'Pinterest' },
    { symbol: 'TWTR', name: 'Twitter X' },
    { symbol: 'SPOT', name: 'Spotify' },
    { symbol: 'SHOP', name: 'Shopify' },
    { symbol: 'SQ', name: 'Block Square' },
    { symbol: 'COIN', name: 'Coinbase' },
    { symbol: 'HOOD', name: 'Robinhood' },
    { symbol: 'SOFI', name: 'SoFi Technologies' },
    { symbol: 'PLTR', name: 'Palantir' },
    { symbol: 'SNOW', name: 'Snowflake' },
    { symbol: 'DDOG', name: 'Datadog' },
    { symbol: 'CRWD', name: 'CrowdStrike' },
    { symbol: 'ZS', name: 'Zscaler' },
    { symbol: 'OKTA', name: 'Okta' },
    { symbol: 'NET', name: 'Cloudflare' },
    { symbol: 'TWLO', name: 'Twilio' },
    { symbol: 'MDB', name: 'MongoDB' },
    { symbol: 'GTLB', name: 'GitLab' },
    { symbol: 'PATH', name: 'UiPath' },
    { symbol: 'AI', name: 'C3.ai' },
    { symbol: 'SOUN', name: 'SoundHound AI' },
    { symbol: 'BBAI', name: 'BigBear.ai' },
    { symbol: 'SPY', name: 'S&P 500 ETF' },
    { symbol: 'QQQ', name: 'Nasdaq 100 ETF' },
    { symbol: 'IWM', name: 'Russell 2000 ETF' },
    { symbol: 'VTI', name: 'Vanguard Total Market ETF' },
    { symbol: 'GLD', name: 'Gold ETF' },
    { symbol: 'SLV', name: 'Silver ETF' },
    { symbol: 'TLT', name: 'Treasury Bond ETF' },
    { symbol: 'ARKK', name: 'ARK Innovation ETF' },
  ];

  private readonly availableStocks = this.stockDirectory.map(s => s.symbol);

  private readonly avgCompositeScore = signal<number | null>(null);
  private readonly activeSignalsCount = signal<number | null>(null);

  readonly highlightStats = computed(() => {
    const score = this.avgCompositeScore();
    const signals = this.activeSignalsCount();

    const sentimentValue = score === null
      ? '--'
      : ((score - 0.5) * 200 >= 0 ? '+' : '') + ((score - 0.5) * 200).toFixed(1) + '%';

    const confidenceValue = score === null
      ? '--'
      : (score * 100).toFixed(0) + '%';

    return [
      { label: 'Trending Sentiment', value: sentimentValue, meta: 'Across watchlist today' },
      { label: 'Active Signals', value: signals === null ? '--' : String(signals), meta: 'AI recommendations' },
      { label: 'AI Confidence', value: confidenceValue, meta: 'Weighted ensemble score' }
    ];
  });

  readonly trendSnapshots = signal<TrendSnapshot[]>([]);

  private readonly compositeScores = signal<Record<string, number>>({});

  readonly marketSummary = signal<{ summary: string; bullishCount: number; bearishCount: number; holdCount: number } | null>(null);

  readonly chartStocks = computed<ChartStock[]>(() =>
    this.trendSnapshots().map(s => ({
      symbol: s.symbol,
      compositeScore: this.compositeScores()[s.symbol],
    }))
  );

  ngOnInit(): void {
    this.loadWatchlist();

    this.refreshSubscription = interval(15000).pipe(
      filter(() => document.visibilityState === 'visible')
    ).subscribe(() => {
      this.loadStockPrices();
    });

    this.robinhoodService.getPortfolio().subscribe({
      next: (p) => this.accountData.set(p),
      error: (err) => console.error('Account data error:', err)
    });

    this.recommendationsService.getRecommendations().subscribe({
      next: (recs) => {
        const scores = recs
          .map(r => r.compositeScore)
          .filter((s): s is number => s !== null);
        if (scores.length > 0) {
          const avg = scores.reduce((a, b) => a + b, 0) / scores.length;
          this.avgCompositeScore.set(avg);
        }
        this.activeSignalsCount.set(recs.length);
        this.showDeck.set(recs.some(r => new Date(r.expiresAt) > new Date()));
        const bySymbol: Record<string, number> = {};
        recs.forEach(r => { if (r.compositeScore !== null) bySymbol[r.symbol] = r.compositeScore; });
        this.compositeScores.set(bySymbol);
      },
      error: (err) => console.error('Recommendations error:', err)
    });

    this.recommendationsService.getMarketSummary().subscribe({
      next: (s) => this.marketSummary.set(s),
      error: () => {}
    });

    this.newsService.getLatestNews(3).subscribe({
      next: (res) => this.latestNews.set((res?.articles ?? []).slice(0, 3)),
      error: () => this.latestNews.set([])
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

  getStockName(symbol: string): string {
    return this.stockDirectory.find(s => s.symbol === symbol)?.name ?? '';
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
    this.configureBtn?.nativeElement.focus();
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.isModalOpen()) this.closeModal();
  }

  formatArticleTime(timestamp: string): string {
    const d = new Date(timestamp);
    if (isNaN(d.getTime())) return '';
    return d.toLocaleString('en-US', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
  }

  onHitKey(event: Event, symbol: string): void {
    event.preventDefault();
    this.addStockToWatchlist(symbol);
  }

  onModalSearchInput(value: string): void {
    this.modalSearchQuery.set(value);
    if (!value || value.length < 1) {
      this.modalSearchResults.set([]);
      return;
    }
    const query = value.trim().toUpperCase();
    const queryLower = value.trim().toLowerCase();
    const matches = this.stockDirectory
      .filter(s => s.symbol.includes(query) || s.name.toLowerCase().includes(queryLower))
      .slice(0, 10)
      .map(s => s.symbol);
    // If the typed value is a valid ticker not in our list, offer it anyway
    const isValidTicker = /^[A-Z]{1,10}$/.test(query);
    const custom = isValidTicker && !matches.includes(query) ? [query] : [];
    this.modalSearchResults.set([...matches, ...custom]);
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
