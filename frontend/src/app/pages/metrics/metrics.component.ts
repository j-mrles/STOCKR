import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicFooterComponent } from '../../shared/public-chrome/public-footer.component';
import { PublicHeaderComponent } from '../../shared/public-chrome/public-header.component';

interface Metric {
  value: string;
  unit?: string;
  label: string;
}

interface MetricGroup {
  id: string;
  title: string;
  intro: string;
  metrics: Metric[];
}

/**
 * Every number here is backed by code: quote refresh (home.component.ts), price history and
 * news window (auth_service/signals.py), expiry (TradeRecommendation.cs), weights (signals.py).
 * Keep them in sync if those change.
 */
@Component({
  standalone: true,
  selector: 'app-metrics',
  templateUrl: './metrics.component.html',
  styleUrls: ['../public/public-sections.scss', './metrics.component.scss'],
  imports: [CommonModule, RouterLink, PublicHeaderComponent, PublicFooterComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MetricsComponent {
  readonly groups: MetricGroup[] = [
    {
      id: 'data',
      title: 'Data',
      intro: 'What every card is built from.',
      metrics: [
        { value: '15', unit: 's', label: 'Quote refresh on Home' },
        { value: '2', unit: 'yrs', label: 'Daily price history per stock' },
        { value: '48', unit: 'h', label: 'News lookback for sentiment' },
        { value: '50', unit: 'bars', label: 'Minimum history to score a stock' },
      ],
    },
    {
      id: 'signals',
      title: 'Signals',
      intro: 'How the watchlist gets ranked.',
      metrics: [
        { value: '5', label: 'Scored inputs in the opportunity score' },
        { value: '0–1', label: 'Opportunity score range' },
        { value: '3', label: 'Possible calls: Buy, Hold, Sell' },
        { value: '3', label: 'Risk levels: Low, Medium, High' },
      ],
    },
    {
      id: 'safety',
      title: 'Safety',
      intro: 'The limits that protect real orders.',
      metrics: [
        { value: '0', label: 'Orders placed without your approval' },
        { value: '1', label: 'Confirmation step before any order' },
        { value: '4', unit: 'h', label: 'Longest a card stays valid' },
        { value: '1', label: 'Order per approval, even if tapped twice' },
      ],
    },
  ];
}
