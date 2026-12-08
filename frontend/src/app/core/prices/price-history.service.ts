import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { APP_CONFIG } from '../config/app.config';

export interface PricePoint {
  time: number;
  open: number | null;
  high: number | null;
  low: number | null;
  close: number | null;
  volume: number | null;
}

export interface PredictionPoint {
  time: number;
  close: number;
}

export interface PriceHistory {
  symbol: string;
  period: string;
  prices: PricePoint[];
  prediction: PredictionPoint[];
}

export type ChartPeriod = '1d' | '1w' | '1mo' | '1y' | 'max';

@Injectable({ providedIn: 'root' })
export class PriceHistoryService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getHistory(symbol: string, period: ChartPeriod, compositeScore?: number): Observable<PriceHistory> {
    let url = `${this.config.apiUrl}/api/prices/${symbol}/history?period=${period}`;
    if (compositeScore !== undefined) url += `&compositeScore=${compositeScore}`;
    return this.http.get<PriceHistory>(url);
  }

  getBatchHistory(
    stocks: { symbol: string; compositeScore?: number }[],
    period: ChartPeriod
  ): Observable<Record<string, PriceHistory>> {
    const symbols = stocks.map(s => s.symbol).join(',');
    const scores = stocks.map(s => s.compositeScore ?? '').join(',');
    let url = `${this.config.apiUrl}/api/prices/batch?symbols=${encodeURIComponent(symbols)}&period=${period}`;
    if (scores.replace(/,/g, '').length > 0) url += `&compositeScores=${encodeURIComponent(scores)}`;
    return this.http.get<{ results: Record<string, PriceHistory> }>(url).pipe(
      // The API camel-cases dictionary keys ("aapl"); normalize back to ticker case.
      map(r => Object.fromEntries(
        Object.entries(r.results ?? {}).map(([k, v]) => [k.toUpperCase(), v])
      ))
    );
  }
}
