import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Input,
  OnDestroy,
  OnInit,
  signal,
  ViewChild
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import {
  RecommendationsService,
  RecommendationResponse,
  CardUiState,
  ApproveResponse
} from '../../core/recommendations/recommendations.service';

/**
 * D-06 pitch rule: the first sentence of the reasoning. Splits on the first . ! or ?
 * that is followed by whitespace, so decimals such as "61.2" never split.
 */
export function firstSentence(text: string | null | undefined): string {
  // WR-02: a recommendation with null reasoning must not crash the whole deck.
  const trimmed = (text ?? '').trim();
  const match = trimmed.match(/^[\s\S]*?[.!?](?=\s)/);
  return match ? match[0] : trimmed;
}

@Component({
  standalone: true,
  selector: 'app-signal-deck',
  imports: [CommonModule, RouterLink],
  templateUrl: './signal-deck.component.html',
  styleUrls: ['./signal-deck.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class SignalDeckComponent implements OnInit, OnDestroy {
  private readonly recommendationsService = inject(RecommendationsService);
  private readonly destroy$ = new Subject<void>();

  /** Home embed passes true to show the "Go to Approvals" link on the eyebrow row. */
  @Input() showApprovalsLink = false;

  readonly recommendations = signal<RecommendationResponse[]>([]);
  readonly loading = signal(false);
  readonly loadError = signal<string | null>(null);
  readonly cardState = signal<Map<number, CardUiState>>(new Map());

  /** UI-only position in the deck; never persisted, advances only on an explicit press. */
  readonly deckIndex = signal(0);
  /** Re-homed reject failure message (was the page-level analyzeError). */
  readonly actionError = signal<string | null>(null);

  /** One-element array so the card node is recreated per card (trackBy id). */
  readonly currentCard = computed<RecommendationResponse[]>(() => {
    const rec = this.recommendations()[this.deckIndex()];
    return rec ? [rec] : [];
  });
  readonly isDone = computed(
    () => this.recommendations().length > 0 && this.deckIndex() >= this.recommendations().length
  );
  readonly progressLabel = computed(() => {
    const total = this.recommendations().length;
    return `Signal ${Math.min(this.deckIndex() + 1, total)} of ${total}`;
  });

  /** D-02: true during the 250ms exit window; presses are ignored while set. */
  readonly leaving = signal(false);
  private advanceTimer?: ReturnType<typeof setTimeout>;
  /** Set after an advance so the next card heading receives focus (Pitfall 5). */
  private focusNextHeading = false;

  /**
   * CR-01: when the confirmation row opens, focus goes to the confirm SENTENCE, never to the
   * Confirm button. Focusing the button let a held Enter key (keyboard auto-repeat) on Approve
   * fall straight through into Confirm and place a real order without a deliberate second press.
   */
  @ViewChild('confirmText')
  set confirmText(ref: ElementRef<HTMLElement> | undefined) {
    ref?.nativeElement.focus();
  }

  /** WR-01: rejects currently in flight, so a second Confirm cannot send a duplicate reject. */
  private readonly rejectInFlight = new Set<number>();

  @ViewChild('deckTicker')
  set deckTicker(ref: ElementRef<HTMLElement> | undefined) {
    if (ref && this.focusNextHeading) {
      this.focusNextHeading = false;
      ref.nativeElement.focus();
    }
  }

  @ViewChild('doneHeading')
  set doneHeading(ref: ElementRef<HTMLElement> | undefined) {
    if (ref) {
      this.focusNextHeading = false;
      ref.nativeElement.focus();
    }
  }

  ngOnInit(): void {
    this.loadRecommendations();
  }

  ngOnDestroy(): void {
    clearTimeout(this.advanceTimer);
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadRecommendations(): void {
    clearTimeout(this.advanceTimer);
    this.leaving.set(false);
    this.loading.set(true);
    this.recommendationsService.getRecommendations().pipe(takeUntil(this.destroy$)).subscribe({
      next: (recs) => {
        this.recommendations.set(recs);
        this.deckIndex.set(0);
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
    // WR-01: enforce in the component what the template's [disabled] binding expresses, so a
    // stale OnPush view (expired while the row sat open) or a fast second press cannot act.
    if (state.submitting || state.outcome !== null || this.rejectInFlight.has(id)) return;
    const rec = this.recommendations().find((r) => r.id === id);
    if (!rec || this.isExpired(rec.expiresAt)) return;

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
      this.actionError.set(null);
      this.rejectInFlight.add(id);
      this.recommendationsService.reject(id).pipe(takeUntil(this.destroy$)).subscribe({
        next: () => {
          this.rejectInFlight.delete(id);
          const newMap = new Map(this.cardState());
          newMap.set(id, {
            ...this.getCardState(id),
            pendingConfirm: null,
            outcome: 'rejected'
          });
          this.cardState.set(newMap);
        },
        error: (err) => {
          this.rejectInFlight.delete(id);
          console.error('Reject failed:', err);
          this.actionError.set('Rejection failed. Please try again.');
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

  formatSignalValue(value: number | null | undefined): string {
    if (value === null || value === undefined) return '--';
    return value.toFixed(2);
  }

  // ── Deck-only members ──

  trackById(_index: number, rec: RecommendationResponse): number {
    return rec.id;
  }

  pitch(rec: RecommendationResponse): string {
    return firstSentence(rec.reasoning);
  }

  isLast(): boolean {
    return this.deckIndex() === this.recommendations().length - 1;
  }

  /** Explicit Next signal / Finish press only; never called automatically (D-02, D-03). */
  advance(): void {
    if (this.leaving()) return;
    this.actionError.set(null);
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      this.step();
      return;
    }
    this.leaving.set(true);
    this.advanceTimer = setTimeout(() => {
      this.step();
      this.leaving.set(false);
    }, 250);
  }

  reviewSignals(): void {
    this.actionError.set(null);
    this.focusNextHeading = true;
    this.deckIndex.set(0);
  }

  private step(): void {
    this.focusNextHeading = true;
    this.deckIndex.update(i => i + 1);
  }

  /** D-07: decorative dot count behind the strength word. */
  strengthLevel(strength: string): number {
    if (strength === 'Strong') return 3;
    if (strength === 'Moderate') return 2;
    return 1;
  }

  tallyStatus(rec: RecommendationResponse, index: number): string {
    const outcome = this.getCardState(rec.id).outcome;
    if (outcome === 'approved') return 'Approved';
    if (outcome === 'rejected') return 'Rejected';
    if (this.isExpired(rec.expiresAt)) return 'Expired';
    if (index === this.deckIndex()) return 'Now showing';
    return 'Up next';
  }

  /** D-06: show the full reasoning under Tell me more only when it adds something. */
  showFullReasoning(rec: RecommendationResponse): boolean {
    return (rec.reasoning ?? '').trim() !== this.pitch(rec);
  }
}
