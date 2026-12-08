import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit, signal, ViewChild } from '@angular/core';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { RecommendationsService } from '../../core/recommendations/recommendations.service';
import { SignalDeckComponent } from '../../shared/signal-deck/signal-deck.component';

@Component({
  standalone: true,
  selector: 'app-approvals',
  imports: [CommonModule, SignalDeckComponent],
  templateUrl: './approvals.component.html',
  styleUrls: ['./approvals.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ApprovalsComponent implements OnInit, OnDestroy {
  private readonly recommendationsService = inject(RecommendationsService);
  private readonly destroy$ = new Subject<void>();

  @ViewChild(SignalDeckComponent) private deck?: SignalDeckComponent;

  readonly analyzing = signal(false);
  readonly analyzeError = signal<string | null>(null);
  readonly lastRunAt = signal<Date | null>(null);

  ngOnInit(): void {
    // Show when the newest existing recommendation was generated, not just runs from this session.
    this.recommendationsService.getRecommendations().pipe(takeUntil(this.destroy$)).subscribe({
      next: (recs) => {
        const newest = recs
          .map(r => new Date(r.generatedAt).getTime())
          .filter(t => !Number.isNaN(t))
          .reduce((a, b) => Math.max(a, b), 0);
        if (newest > 0 && !this.lastRunAt()) this.lastRunAt.set(new Date(newest));
      },
      error: () => {}
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  triggerAnalysis(): void {
    if (this.analyzing()) return;
    this.analyzing.set(true);
    this.analyzeError.set(null);

    this.recommendationsService.triggerAnalysis().pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.analyzing.set(false);
        this.lastRunAt.set(new Date());
        this.deck?.loadRecommendations();
      },
      error: (err) => {
        console.error('Analysis failed:', err);
        this.analyzeError.set('Analysis failed. Please try again.');
        this.analyzing.set(false);
      }
    });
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
}
