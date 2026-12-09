import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Observable, retry, timer, throwError } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

export interface IndicatorData {
  rsi: number | null;
  macd: number | null;
  macd_histogram: number | null;
  macd_signal: number | null;
  bb_upper: number | null;
  bb_middle: number | null;
  bb_lower: number | null;
  ema_20: number | null;
  ema_50: number | null;
  sma_50: number | null;
  sma_200: number | null;
  volume_zscore: number | null;
  momentum_5d: number | null;
  momentum_20d: number | null;
  sentiment_score: number | null;
}

export interface RecommendationResponse {
  id: number;
  symbol: string;
  action: string;
  strength: string;
  evidence: string;
  reasoning: string;
  riskLevel: string;
  compositeScore: number | null;
  generatedAt: string;
  expiresAt: string;
  indicatorData: IndicatorData | null;
}

export interface CardUiState {
  expanded: boolean;
  pendingConfirm: 'approve' | 'reject' | null;
  outcome: 'approved' | 'rejected' | null;
  orderId?: string | null;
  errorMessage?: string | null;
  submitting?: boolean;
}

export interface ActionStats {
  count: number;
  hitRate: number | null;
  avgExcessReturn: number | null;
}

export interface SentimentModelStats {
  model: 'vader' | 'finbert' | string;
  samples: number;
  correlation: number | null;
}

export interface HorizonPerformance {
  tradingDays: number;
  samples: number;
  enoughData: boolean;
  avgExcessReturn: number | null;
  directionalHitRate: number | null;
  scoreCorrelation: number | null;
  buy: ActionStats;
  sell: ActionStats;
  hold: ActionStats;
  sentiment: SentimentModelStats[];
}

export interface PerformanceReport {
  generatedAt: string;
  benchmark: string;
  trackedRecommendations: number;
  uniqueSignals: number;
  minimumSamplesForConclusions: number;
  horizons: HorizonPerformance[];
}

export interface ApproveResponse {
  orderId: string | null;
  idempotent?: boolean;
}

@Injectable({ providedIn: 'root' })
export class RecommendationsService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getRecommendations(): Observable<RecommendationResponse[]> {
    // The API sleeps when idle and takes a while to wake, so the first request can fail
    // with a network error or gateway status. Retry those a few times before giving up.
    return this.http.get<RecommendationResponse[]>(
      `${this.config.apiUrl}/api/recommendations`
    ).pipe(
      retry({
        count: 3,
        delay: (err: unknown, attempt: number) =>
          err instanceof HttpErrorResponse && [0, 500, 502, 503, 504].includes(err.status)
            ? timer(attempt * 3000)
            : throwError(() => err),
      })
    );
  }

  triggerAnalysis(): Observable<{ count: number }> {
    return this.http.post<{ count: number }>(
      `${this.config.apiUrl}/api/recommendations/analyze`,
      {}
    );
  }

  approve(id: number): Observable<ApproveResponse> {
    return this.http.post<ApproveResponse>(
      `${this.config.apiUrl}/api/recommendations/${id}/approve`,
      {}
    );
  }

  reject(id: number): Observable<void> {
    return this.http.post<void>(
      `${this.config.apiUrl}/api/recommendations/${id}/reject`,
      {}
    );
  }

  /** System-wide track record: how past picks moved versus SPY after 1, 5 and 20 trading days. */
  getPerformance(): Observable<PerformanceReport> {
    return this.http.get<PerformanceReport>(`${this.config.apiUrl}/api/recommendations/performance`);
  }

  getMarketSummary(): Observable<{ summary: string; generatedAt: string; bullishCount: number; bearishCount: number; holdCount: number }> {
    return this.http.get<{ summary: string; generatedAt: string; bullishCount: number; bearishCount: number; holdCount: number }>(
      `${this.config.apiUrl}/api/recommendations/market-summary`
    );
  }
}
