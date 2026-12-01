import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

export interface NewsArticle {
  title: string;
  summary: string;
  source: string;
  timestamp: string;
  url: string;
  scraped_at: string;
  relevant_symbols?: string[];
}

export interface NewsResponse {
  status: string;
  count: number;
  articles: NewsArticle[];
}

@Injectable({ providedIn: 'root' })
export class NewsService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getLatestNews(limit: number = 20): Observable<NewsResponse> {
    const url = `${this.config.apiUrl}/api/news?limit=${limit}`;
    return this.http.get<NewsResponse>(url);
  }

  getPortfolioNews(symbols: string[], limit: number = 20): Observable<NewsResponse> {
    const symbolParam = symbols.join(',');
    const url = `${this.config.apiUrl}/api/news/portfolio?symbols=${encodeURIComponent(symbolParam)}&limit=${limit}`;
    return this.http.get<NewsResponse>(url);
  }
}

