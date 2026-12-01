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
import { catchError } from 'rxjs/operators';
import { PriceHistoryService, ChartPeriod } from '../../core/prices/price-history.service';

export interface ChartStock {
  symbol: string;
  compositeScore?: number;
}

const PALETTE = [
  '#00e5ff', '#7c4dff', '#ff6d00', '#00e676',
  '#ff4081', '#ffea00', '#00bfa5', '#ff6e40',
];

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

  private chart: IChartApi | null = null;
  private seriesMap: StockSeries[] = [];
  private initialized = false;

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
      this.loadAll();
    }
  }

  ngOnDestroy(): void {
    this.chart?.remove();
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
    return PALETTE[idx % PALETTE.length];
  }

  private initChart(): void {
    const el = this.chartContainer.nativeElement;
    this.chart = createChart(el, {
      layout: {
        background: { type: ColorType.Solid, color: '#0d1117' },
        textColor: '#8b949e',
      },
      grid: {
        vertLines: { color: '#1c2128' },
        horzLines: { color: '#1c2128' },
      },
      crosshair: {
        vertLine: { color: '#444c56' },
        horzLine: { color: '#444c56' },
      },
      rightPriceScale: { borderColor: '#1c2128' },
      timeScale: { borderColor: '#1c2128', timeVisible: true },
      width: el.clientWidth,
      height: 320,
    });

    const resizeObserver = new ResizeObserver(() => {
      this.chart?.applyOptions({ width: el.clientWidth });
    });
    resizeObserver.observe(el);
  }

  private clearSeries(): void {
    this.seriesMap.forEach(s => {
      try { this.chart?.removeSeries(s.priceSeries); } catch {}
      try { this.chart?.removeSeries(s.predSeries); } catch {}
    });
    this.seriesMap = [];
  }

  private loadAll(): void {
    if (!this.chart || this.stocks.length === 0) return;
    this.loading.set(true);
    this.error.set(null);
    this.clearSeries();

    // init toggles for new stocks
    const toggles: Record<string, boolean> = { ...this.stockToggles() };
    this.stocks.forEach(s => { if (toggles[s.symbol] === undefined) toggles[s.symbol] = true; });
    this.stockToggles.set(toggles);

    const period = this.activePeriod();

    this.priceHistoryService.getBatchHistory(
      this.stocks.map(s => ({ symbol: s.symbol, compositeScore: s.compositeScore })),
      period
    ).pipe(
      catchError(() => {
        this.error.set('Failed to load chart data.');
        this.loading.set(false);
        return [];
      })
    ).subscribe(batchResults => {
      this.stocks.forEach((stock, idx) => {
        const data = batchResults[stock.symbol];
        if (!data || !this.chart) return;

        const color = PALETTE[idx % PALETTE.length];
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
      this.loading.set(false);
    });
  }
}
