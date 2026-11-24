import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import {
  RecommendationsService,
  RecommendationResponse,
  CardUiState,
  ApproveResponse
} from '../../core/recommendations/recommendations.service';

@Component({
  standalone: true,
  selector: 'app-approvals',
  imports: [CommonModule],
  templateUrl: './approvals.component.html',
  styleUrls: ['./approvals.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ApprovalsComponent implements OnInit, OnDestroy {
  private readonly recommendationsService = inject(RecommendationsService);
  private readonly destroy$ = new Subject<void>();

  readonly recommendations = signal<RecommendationResponse[]>([]);
  readonly loading = signal(false);
  readonly analyzing = signal(false);
  readonly analyzeError = signal<string | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly lastRunAt = signal<Date | null>(null);
  readonly cardState = signal<Map<number, CardUiState>>(new Map());

  ngOnInit(): void {
    this.loadRecommendations();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadRecommendations(): void {
    this.loading.set(true);
    this.recommendationsService.getRecommendations().pipe(takeUntil(this.destroy$)).subscribe({
      next: (recs) => {
        this.recommendations.set(recs);
        this.loading.set(false);
        this.loadError.set(null);
        const map = new Map<number, CardUiState>();
        recs.forEach(r => {
          const existing = this.cardState().get(r.id);
          map.set(r.id, existing ?? { expanded: false, pendingConfirm: null, outcome: null });
        });
        this.cardState.set(map);
      },
      error: (err) => {
        console.error('Failed to load recommendations:', err);
        this.loading.set(false);
        this.loadError.set('Failed to load recommendations. Please refresh the page.');
      }
    });
  }

  triggerAnalysis(): void {
    if (this.analyzing()) return;
    this.analyzing.set(true);
    this.analyzeError.set(null);

    this.recommendationsService.triggerAnalysis().pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.analyzing.set(false);
        this.lastRunAt.set(new Date());
        this.loadRecommendations();
      },
      error: (err) => {
        console.error('Analysis failed:', err);
        this.analyzeError.set('Analysis failed. Please try again.');
        this.analyzing.set(false);
      }
    });
  }

  toggleExpand(id: number): void {
    const current = this.getCardState(id);
    const newMap = new Map(this.cardState());
    newMap.set(id, { ...current, expanded: !current.expanded });
    this.cardState.set(newMap);
  }

  startConfirm(id: number, action: 'approve' | 'reject'): void {
    const current = this.getCardState(id);
    const newMap = new Map(this.cardState());
    newMap.set(id, { ...current, pendingConfirm: action });
    this.cardState.set(newMap);
  }

  cancelConfirm(id: number): void {
    const current = this.getCardState(id);
    const newMap = new Map(this.cardState());
    newMap.set(id, { ...current, pendingConfirm: null });
    this.cardState.set(newMap);
  }

  confirmAction(id: number): void {
    const state = this.getCardState(id);
    if (!state.pendingConfirm) return;

    const action = state.pendingConfirm;

    if (action === 'approve') {
      const newMap = new Map(this.cardState());
      newMap.set(id, { ...this.getCardState(id), submitting: true });
      this.cardState.set(newMap);

      this.recommendationsService.approve(id).pipe(takeUntil(this.destroy$)).subscribe({
        next: (response: ApproveResponse) => {
          const m = new Map(this.cardState());
          m.set(id, {
            ...this.getCardState(id),
            pendingConfirm: null,
            outcome: 'approved',
            orderId: response.orderId ?? null,
            submitting: false,
            errorMessage: null
          });
          this.cardState.set(m);
        },
        error: (err) => {
          console.error('Approve failed:', err);
          const errorMessage: string = err?.error?.error ?? 'Order could not be placed. Please try again.';
          const m = new Map(this.cardState());
          m.set(id, {
            ...this.getCardState(id),
            pendingConfirm: null,
            submitting: false,
            errorMessage
          });
          this.cardState.set(m);
        }
      });
    } else {
      this.recommendationsService.reject(id).pipe(takeUntil(this.destroy$)).subscribe({
        next: () => {
          const newMap = new Map(this.cardState());
          newMap.set(id, {
            ...this.getCardState(id),
            pendingConfirm: null,
            outcome: 'rejected'
          });
          this.cardState.set(newMap);
        },
        error: (err) => {
          console.error('Reject failed:', err);
          this.analyzeError.set('Rejection failed. Please try again.');
        }
      });
    }
  }

  getAge(generatedAt: string): string {
    const diffMs = Date.now() - new Date(generatedAt).getTime();
    const diffMin = Math.floor(diffMs / 60000);
    if (diffMin < 60) return `Generated ${diffMin}m ago`;
    const diffH = Math.floor(diffMin / 60);
    return `Generated ${diffH}h ago`;
  }

  getTimeRemaining(expiresAt: string): string {
    const diffMs = new Date(expiresAt).getTime() - Date.now();
    if (diffMs <= 0) return 'Expired';
    const diffMin = Math.floor(diffMs / 60000);
    if (diffMin < 60) return `Expires in ${diffMin}m`;
    const diffH = Math.floor(diffMin / 60);
    return `Expires in ${diffH}h`;
  }

  isExpired(expiresAt: string): boolean {
    return new Date(expiresAt) <= new Date();
  }

  getCardState(id: number): CardUiState {
    return this.cardState().get(id) ?? { expanded: false, pendingConfirm: null, outcome: null, orderId: null, errorMessage: null, submitting: false };
  }

  getConfirmText(rec: RecommendationResponse, action: 'approve' | 'reject'): string {
    if (action === 'approve') {
      if (rec.action === 'Buy') {
        return `You are about to place a market buy order for ${rec.symbol}. Confirm?`;
      }
      if (rec.action === 'Sell') {
        return `You are about to place a market sell order for ${rec.symbol}. Confirm?`;
      }
      return `You are about to place a market order for ${rec.symbol}. Confirm?`;
    }
    return `Reject this recommendation for ${rec.symbol}?`;
  }

  getLastRunLabel(): string {
    const t = this.lastRunAt();
    if (!t) return 'No analysis run yet';
    const diffMs = Date.now() - t.getTime();
    const diffMin = Math.floor(diffMs / 60000);
    if (diffMin < 1) return 'Last run: just now';
    if (diffMin < 60) return `Last run: ${diffMin} minutes ago`;
    const diffH = Math.floor(diffMin / 60);
    return `Last run: ${diffH} hours ago`;
  }

  formatSignalValue(value: number | null | undefined): string {
    if (value === null || value === undefined) return '--';
    return value.toFixed(2);
  }
}
