import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Input,
  OnChanges,
  OnDestroy,
  SimpleChanges,
  ViewChild,
  signal,
  computed,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { inject } from '@angular/core';
import {
  createChart,
  IChartApi,
  ISeriesApi,
  LineSeries,
  LineStyle,
  UTCTimestamp,
  ColorType,
} from 'lightweight-charts';
import { EMPTY, Subscription } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { PriceHistoryService, ChartPeriod } from '../../core/prices/price-history.service';

export interface ChartStock {
  symbol: string;
  compositeScore?: number;
}

// Series colors: categorical, >= 4.73:1 on the cream card. The only color literals in this file.
const CHART_PALETTE = ['#1D4ED8', '#B45309', '#7E22CE', '#0F766E', '#BE185D', '#4D7C0F', '#0369A1', '#52524E'] as const;

/** Identity of a chart input: symbols and composite scores only, so a new array with equal content compares equal. */
function stocksKey(stocks: ChartStock[]): string {
  return stocks.map(s => s.symbol + ':' + (s.compositeScore ?? '')).join('|');
}

// eslint-disable-next-line @typescript-eslint/no-explicit-any
type AnyLineSeries = ISeriesApi<any>;

interface StockSeries {
  symbol: string;
  color: string;
  priceSeries: AnyLineSeries;
  predSeries: AnyLineSeries;
  visible: boolean;
}

@Component({
  standalone: true,
  selector: 'app-stock-chart',
  imports: [CommonModule],
  templateUrl: './stock-chart.component.html',
  styleUrls: ['./stock-chart.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StockChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @ViewChild('chartContainer', { static: true }) chartContainer!: ElementRef<HTMLDivElement>;
  @Input() stocks: ChartStock[] = [];

  private readonly priceHistoryService = inject(PriceHistoryService);

  readonly periods: { label: string; value: ChartPeriod }[] = [
    { label: '1D', value: '1d' },
    { label: '1W', value: '1w' },
    { label: '1M', value: '1mo' },
    { label: '1Y', value: '1y' },
    { label: 'ALL', value: 'max' },
  ];

  readonly activePeriod = signal<ChartPeriod>('1mo');
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly stockToggles = signal<Record<string, boolean>>({});

  readonly visibleStocks = computed(() => {
    const toggles = this.stockToggles();
    return this.stocks.filter(s => toggles[s.symbol] !== false);
  });

  /** Test hook: reflects the chart's ACTUAL series (not seriesMap), so any duplicate the chart holds is visible. */
  readonly seriesProbe = signal<{ count: number; titles: string; colors: string }>({ count: 0, titles: '', colors: '' });

  private chart: IChartApi | null = null;
  private seriesMap: StockSeries[] = [];
  private initialized = false;
  private loadSub: Subscription | null = null;
  private loadedKey: string | null = null;

  ngAfterViewInit(): void {
    this.initChart();
    this.initialized = true;
    if (this.stocks.length > 0) this.loadAll();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['stocks'] && this.initialized) {
      const toggles: Record<string, boolean> = {};
      this.stocks.forEach(s => { toggles[s.symbol] = this.stockToggles()[s.symbol] ?? true; });
      this.stockToggles.set(toggles);
      // A fresh array with the same symbols and scores (quote refresh) must not reload the chart.
      if (this.initialized && stocksKey(this.stocks) !== this.loadedKey) this.loadAll();
    }
  }

  ngOnDestroy(): void {
    this.loadSub?.unsubscribe();
    this.loadSub = null;
    this.chart?.remove();
    this.chart = null;
  }

  setPeriod(period: ChartPeriod): void {
    this.activePeriod.set(period);
    this.loadAll();
  }

  toggleStock(symbol: string): void {
    const current = this.stockToggles();
    const next = { ...current, [symbol]: !(current[symbol] ?? true) };
    this.stockToggles.set(next);
    const series = this.seriesMap.find(s => s.symbol === symbol);
    if (series) {
      const visible = next[symbol] ?? true;
      series.priceSeries.applyOptions({ visible });
      series.predSeries.applyOptions({ visible });
    }
  }

  isStockVisible(symbol: string): boolean {
    return this.stockToggles()[symbol] ?? true;
  }

  colorFor(symbol: string): string {
    const idx = this.stocks.findIndex(s => s.symbol === symbol);
    return CHART_PALETTE[idx % CHART_PALETTE.length];
  }

  private initChart(): void {
    const el = this.chartContainer.nativeElement;
    // lightweight-charts accepts color strings only, so the CSS tokens are read once here.
    const css = getComputedStyle(document.documentElement);
    const token = (name: string): string => css.getPropertyValue(name).trim();

    this.chart = createChart(el, {
      layout: {
        background: { type: ColorType.Solid, color: token('--card') },
        textColor: token('--ink-secondary'),
      },
      grid: {
        vertLines: { color: token('--cream-200') },
        horzLines: { color: token('--cream-200') },
      },
      crosshair: {
        vertLine: { color: token('--ink-muted') },
        horzLine: { color: token('--ink-muted') },
      },
      rightPriceScale: { borderColor: token('--cream-200') },
      timeScale: { borderColor: token('--cream-200'), timeVisible: true },
      // Width and height follow the container (360px, 280px below 768px) via its own ResizeObserver.
      autoSize: true,
    });
  }

  private clearSeries(): void {
    this.seriesMap.forEach(s => {
      try { this.chart?.removeSeries(s.priceSeries); } catch {}
      try { this.chart?.removeSeries(s.predSeries); } catch {}
    });
    this.seriesMap = [];
    this.syncSeriesProbe();
  }

  private syncSeriesProbe(): void {
    const all: AnyLineSeries[] = this.chart ? this.chart.panes().flatMap(p => p.getSeries()) : [];
    const titles = all
      .map(s => (s.options() as { title?: string }).title ?? '')
      .filter(t => t.length > 0)
      .join(',');
    // SYMBOL:COLOR for each titled (price) series, read from the series' own options: the line the chart actually drew.
    const colors = all
      .map(s => ({ title: (s.options() as { title?: string }).title ?? '', color: (s.options() as { color?: string }).color ?? '' }))
      .filter(o => o.title.length > 0)
      .map(o => o.title + ':' + o.color)
      .join(',');
    this.seriesProbe.set({ count: all.length, titles, colors });
  }

  private loadAll(): void {
    // Cancel any in-flight load first: unsubscribing aborts the XHR, so only the newest load can touch the chart.
    this.loadSub?.unsubscribe();
    this.loadSub = null;

    if (!this.chart || this.stocks.length === 0) {
      // An emptied input ends the load just cancelled above, and drops the lines from the last load so the empty state shows.
      // The next non-empty input must always load.
      this.loadedKey = null;
      this.loading.set(false);
      this.clearSeries();
      return;
    }

    const stocks = this.stocks.slice();
    this.loadedKey = stocksKey(stocks);
    const period = this.activePeriod();

    this.loading.set(true);
    this.error.set(null);

    // init toggles for new stocks
    const toggles: Record<string, boolean> = { ...this.stockToggles() };
    stocks.forEach(s => { if (toggles[s.symbol] === undefined) toggles[s.symbol] = true; });
    this.stockToggles.set(toggles);

    this.loadSub = this.priceHistoryService.getBatchHistory(
      stocks.map(s => ({ symbol: s.symbol, compositeScore: s.compositeScore })),
      period
    ).pipe(
      catchError(() => {
        // A failed load must not count as loaded, so the next equal input retries.
        this.loadedKey = null;
        this.clearSeries();
        this.error.set('Failed to load chart data.');
        this.loading.set(false);
        return EMPTY;
      })
    ).subscribe(batchResults => {
      // Clear and rebuild inside the surviving callback, so the old lines stay under the scrim until new data lands.
      this.clearSeries();
      stocks.forEach((stock, idx) => {
        const data = batchResults[stock.symbol];
        if (!data || !this.chart) return;

        const color = CHART_PALETTE[idx % CHART_PALETTE.length];
        const visible = this.stockToggles()[stock.symbol] ?? true;

        const priceSeries = this.chart.addSeries(LineSeries, {
          color, lineWidth: 2, visible,
          priceLineVisible: false, lastValueVisible: true, title: stock.symbol,
        });

        const predSeries = this.chart.addSeries(LineSeries, {
          color, lineWidth: 2, lineStyle: LineStyle.Dashed, visible,
          priceLineVisible: false, lastValueVisible: false, title: '',
        });

        const priceData = data.prices
          .filter(p => p.close !== null)
          .map(p => ({ time: p.time as UTCTimestamp, value: p.close! }));

        const lastPrice = priceData[priceData.length - 1];
        const predData = [
          ...(lastPrice ? [lastPrice] : []),
          ...data.prediction.map(p => ({ time: p.time as UTCTimestamp, value: p.close })),
        ];

        priceSeries.setData(priceData);
        predSeries.setData(predData);
        this.seriesMap.push({ symbol: stock.symbol, color, priceSeries, predSeries, visible });
      });

      this.chart?.timeScale().fitContent();
      this.syncSeriesProbe();
      this.loading.set(false);
    });
  }
}
