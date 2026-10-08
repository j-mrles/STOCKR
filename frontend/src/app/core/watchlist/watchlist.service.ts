import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

@Injectable({ providedIn: 'root' })
export class WatchlistService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getSymbols(): Observable<string[]> {
    return this.http.get<string[]>(`${this.config.apiUrl}/api/watchlist`);
  }

  addSymbol(symbol: string): Observable<void> {
    return this.http.post<void>(
      `${this.config.apiUrl}/api/watchlist`,
      { symbol }
    );
  }

  removeSymbol(symbol: string): Observable<void> {
    return this.http.delete<void>(
      `${this.config.apiUrl}/api/watchlist/${symbol}`
    );
  }
}
