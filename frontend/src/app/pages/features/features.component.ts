import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicFooterComponent } from '../../shared/public-chrome/public-footer.component';
import { PublicHeaderComponent } from '../../shared/public-chrome/public-header.component';

@Component({
  standalone: true,
  selector: 'app-features',
  templateUrl: './features.component.html',
  styleUrls: ['../public/public-sections.scss', './features.component.scss'],
  imports: [CommonModule, RouterLink, PublicHeaderComponent, PublicFooterComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeaturesComponent {
  readonly guardrails = [
    { title: 'You approve every trade', body: 'Nothing is sent to Robinhood until you tap the check and then confirm.' },
    { title: 'Buttons only', body: 'No swipes and no keyboard shortcuts on the deck, so a stray gesture can’t place an order.' },
    { title: 'Tradability check', body: 'Before an order goes out, STOCKR checks the stock can actually be traded right now.' },
    { title: 'One order per approval', body: 'Approving twice by accident does nothing the second time.' },
    { title: 'Signals expire', body: 'A card goes stale after 4 hours or at market close, whichever comes first.' },
    { title: 'Every attempt logged', body: 'Each order attempt is recorded with its symbol, time and outcome.' },
  ];

  readonly tools = [
    { title: 'Home dashboard', body: 'Your deck on top when signals are waiting, then account totals and your watchlist. Quotes refresh every 15 seconds.' },
    { title: 'Portfolio', body: 'Positions and profit and loss synced from your Robinhood account, sortable from the keyboard.' },
    { title: 'Analytics', body: 'Allocation and performance at a glance, with clear next steps when there’s nothing to show yet.' },
    { title: 'News', body: 'Headlines for your watchlist and holdings, each with its sentiment.' },
    { title: 'Trading assistant', body: 'Ask questions about a stock and get suggestions in plain English.' },
    { title: 'Learn', body: 'Short explainers for the indicators behind every card.' },
  ];
}
