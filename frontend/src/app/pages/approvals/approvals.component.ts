import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import {
  RecommendationsService,
  RecommendationResponse,
  CardUiState
} from '../../core/recommendations/recommendations.service';

@Component({
  standalone: true,
  selector: 'app-approvals',
  imports: [CommonModule],
  templateUrl: './approvals.component.html',
  styleUrls: ['./approvals.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ApprovalsComponent implements OnInit {
  private readonly recommendationsService = inject(RecommendationsService);

  readonly recommendations = signal<RecommendationResponse[]>([]);
  readonly loading = signal(false);
  readonly analyzing = signal(false);
  readonly analyzeError = signal<string | null>(null);
  readonly lastRunAt = signal<Date | null>(null);
  readonly cardState = signal<Map<number, CardUiState>>(new Map());

  private debounceTimer: ReturnType<typeof setTimeout> | null = null;

  ngOnInit(): void {
    this.loadRecommendations();
  }

  loadRecommendations(): void {
    this.loading.set(true);
    this.recommendationsService.getRecommendations().subscribe({
      next: (recs) => {
        this.recommendations.set(recs);
        this.loading.set(false);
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
      }
    });
  }

  triggerAnalysis(): void {
    if (this.analyzing()) return;

    this.analyzing.set(true);
    this.analyzeError.set(null);

    this.debounceTimer = setTimeout(() => {
      this.analyzing.set(false);
      this.debounceTimer = null;
    }, 5000);

    this.recommendationsService.triggerAnalysis().subscribe({
      next: () => {
        if (this.debounceTimer !== null) {
          clearTimeout(this.debounceTimer);
          this.debounceTimer = null;
        }
        this.analyzing.set(false);
        this.lastRunAt.set(new Date());
        this.loadRecommendations();
      },
      error: (err) => {
        console.error('Analysis failed:', err);
        this.analyzeError.set('Analysis failed. Please try again.');
        if (this.debounceTimer !== null) {
          clearTimeout(this.debounceTimer);
          this.debounceTimer = null;
        }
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
    const obs = action === 'approve'
      ? this.recommendationsService.approve(id)
      : this.recommendationsService.reject(id);

    obs.subscribe({
      next: () => {
        const newMap = new Map(this.cardState());
        newMap.set(id, {
          ...this.getCardState(id),
          pendingConfirm: null,
          outcome: action === 'approve' ? 'approved' : 'rejected'
        });
        this.cardState.set(newMap);
      },
      error: (err) => {
        console.error('Action failed:', err);
        this.analyzeError.set('Approval unavailable \u2014 order execution is not yet configured.');
      }
    });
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
    return this.cardState().get(id) ?? { expanded: false, pendingConfirm: null, outcome: null };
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
