import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NewsService, NewsArticle } from '../../core/news/news.service';
import { WatchlistService } from '../../core/watchlist/watchlist.service';
import { AuthService } from '../../core/auth/auth.service';

type NewsTab = 'market' | 'portfolio';

@Component({
  selector: 'app-news',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './news.component.html',
  styleUrls: ['./news.component.scss']
})
export class NewsComponent implements OnInit {
  private readonly newsService = inject(NewsService);
  private readonly watchlistService = inject(WatchlistService);
  private readonly authService = inject(AuthService);

  readonly activeTab = signal<NewsTab>('market');
  readonly marketArticles = signal<NewsArticle[]>([]);
  readonly portfolioArticles = signal<NewsArticle[]>([]);
  readonly watchlistSymbols = signal<string[]>([]);
  readonly isLoading = signal(false);
  readonly error = signal<string | null>(null);
  readonly isAuthenticated = this.authService.isAuthenticated;

  ngOnInit(): void {
    this.loadMarketNews();
    if (this.isAuthenticated()) {
      this.loadWatchlistSymbols();
    }
  }

  switchTab(tab: NewsTab): void {
    if (this.activeTab() === tab) return;
    this.activeTab.set(tab);
    this.error.set(null);

    if (tab === 'market' && this.marketArticles().length === 0) {
      this.loadMarketNews();
    } else if (tab === 'portfolio') {
      this.loadPortfolioNews();
    }
  }

  private loadMarketNews(): void {
    this.isLoading.set(true);
    this.error.set(null);

    this.newsService.getLatestNews(30).subscribe({
      next: (response) => {
        this.marketArticles.set(response.articles);
        this.isLoading.set(false);
      },
      error: (err) => {
        console.error('Failed to load market news:', err);
        this.error.set('Failed to load news. Please try again later.');
        this.isLoading.set(false);
      }
    });
  }

  private loadWatchlistSymbols(): void {
    this.watchlistService.getSymbols().subscribe({
      next: (symbols) => {
        this.watchlistSymbols.set(symbols);
      },
      error: () => {
        // Non-critical — portfolio tab will show empty state
      }
    });
  }

  private loadPortfolioNews(): void {
    const symbols = this.watchlistSymbols();
    if (symbols.length === 0 && !this.isAuthenticated()) {
      return;
    }

    this.isLoading.set(true);
    this.error.set(null);

    if (symbols.length === 0) {
      this.isLoading.set(false);
      return;
    }

    this.newsService.getPortfolioNews(symbols, 30).subscribe({
      next: (response) => {
        this.portfolioArticles.set(response.articles);
        this.isLoading.set(false);
      },
      error: (err) => {
        console.error('Failed to load portfolio news:', err);
        this.error.set('Failed to load portfolio news. Please try again later.');
        this.isLoading.set(false);
      }
    });
  }

  get articles(): NewsArticle[] {
    return this.activeTab() === 'market'
      ? this.marketArticles()
      : this.portfolioArticles();
  }

  refreshNews(): void {
    if (this.activeTab() === 'market') {
      this.marketArticles.set([]);
      this.loadMarketNews();
    } else {
      this.portfolioArticles.set([]);
      this.loadPortfolioNews();
    }
  }

  formatTimestamp(timestamp: string): string {
    if (!timestamp) return '';
    try {
      const date = new Date(timestamp);
      const now = new Date();
      const diffMs = now.getTime() - date.getTime();
      const diffHours = Math.floor(diffMs / (1000 * 60 * 60));
      const diffDays = Math.floor(diffHours / 24);

      if (diffDays > 0) {
        return `${diffDays} day${diffDays > 1 ? 's' : ''} ago`;
      } else if (diffHours > 0) {
        return `${diffHours} hour${diffHours > 1 ? 's' : ''} ago`;
      } else {
        const diffMins = Math.floor(diffMs / (1000 * 60));
        return `${diffMins} minute${diffMins !== 1 ? 's' : ''} ago`;
      }
    } catch {
      return timestamp;
    }
  }

  openArticle(url: string): void {
    window.open(url, '_blank', 'noopener,noreferrer');
  }
}
