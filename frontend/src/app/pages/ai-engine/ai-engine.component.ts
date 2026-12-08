import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicFooterComponent } from '../../shared/public-chrome/public-footer.component';
import { PublicHeaderComponent } from '../../shared/public-chrome/public-header.component';

@Component({
  standalone: true,
  selector: 'app-ai-engine',
  templateUrl: './ai-engine.component.html',
  styleUrls: ['../public/public-sections.scss', './ai-engine.component.scss'],
  imports: [CommonModule, RouterLink, PublicHeaderComponent, PublicFooterComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiEngineComponent {
  readonly steps = [
    {
      title: 'Collect',
      body: 'For every stock on your watchlist, STOCKR pulls about two years of daily prices and the last 48 hours of news.',
    },
    {
      title: 'Score',
      body: 'It computes the technical indicators and a news sentiment score, then blends them into one opportunity score from 0 to 1. Stocks without enough history are skipped, not guessed.',
    },
    {
      title: 'Reason',
      body: 'Google Gemini reads those numbers and writes the call: Buy, Hold or Sell, its strength, the risk, and a plain-English reason that quotes the actual values. If the evidence is missing, the answer is rejected and retried once.',
    },
    {
      title: 'You decide',
      body: 'The result becomes a card in your deck. It expires after 4 hours or at market close. Approve and confirm, or pass.',
    },
  ];

  // Mirrors the locked composite weights in auth_service/signals.py.
  readonly weights = [
    { label: 'RSI', detail: 'Overbought or oversold', pct: 25 },
    { label: 'MACD', detail: 'Trend direction and turns', pct: 25 },
    { label: 'Volume', detail: 'Unusual trading activity (z-score)', pct: 20 },
    { label: 'Momentum', detail: '20-day price change', pct: 20 },
    { label: 'Sentiment', detail: 'News tone (VADER)', pct: 10 },
  ];

  readonly context = [
    { title: 'Bollinger Bands', body: 'How stretched the price is against its recent range.' },
    { title: 'EMA and SMA', body: 'Moving averages that show the longer trend.' },
    { title: 'Evidence on every card', body: 'The reasoning must cite the indicator values it used, so you can check the work.' },
  ];
}
