import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

export interface RobinhoodPortfolio {
  totalValue: number;
  buyingPower: number;
  dayChange: number;
  dayChangePercent: number;
}

export interface RobinhoodPosition {
  symbol: string;
  quantity: number;
  averageCost: number;
  currentPrice: number;
  totalValue: number;
  pnL: number;
  pnLPercent: number;
  dayChange: number;
  dayChangePercent: number;
}

export interface RobinhoodOrder {
  id: string;
  symbol: string;
  side: string;
  quantity: number;
  type: string;
  price: number | null;
  status: string;
  createdAt: string;
}

export interface RobinhoodTrade {
  symbol: string;
  side: string;
  quantity: number;
  price: number;
  total: number;
  date: string;
}

@Injectable({ providedIn: 'root' })
export class RobinhoodService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getPortfolio(): Observable<RobinhoodPortfolio> {
    return this.http.get<RobinhoodPortfolio>(`${this.config.apiUrl}/api/robinhood/portfolio`);
  }

  getPositions(): Observable<RobinhoodPosition[]> {
    return this.http.get<RobinhoodPosition[]>(`${this.config.apiUrl}/api/robinhood/positions`);
  }

  getOrders(): Observable<RobinhoodOrder[]> {
    return this.http.get<RobinhoodOrder[]>(`${this.config.apiUrl}/api/robinhood/orders`);
  }

  getTradeHistory(): Observable<RobinhoodTrade[]> {
    return this.http.get<RobinhoodTrade[]>(`${this.config.apiUrl}/api/robinhood/history`);
  }

  getAuthStatus(): Observable<{ connected: boolean }> {
    return this.http.get<{ connected: boolean }>(`${this.config.apiUrl}/api/robinhood/auth/status`);
  }

  login(username: string, password: string): Observable<{ success: boolean; challengeType: string | null; mfaType: string | null; message: string }> {
    return this.http.post<{ success: boolean; challengeType: string | null; mfaType: string | null; message: string }>(
      `${this.config.apiUrl}/api/robinhood/auth/login`, { username, password });
  }

  submitMfa(username: string, password: string, mfaCode: string): Observable<{ success: boolean; message: string }> {
    return this.http.post<{ success: boolean; message: string }>(
      `${this.config.apiUrl}/api/robinhood/auth/mfa`, { username, password, mfaCode });
  }

  disconnect(): Observable<void> {
    return this.http.delete<void>(`${this.config.apiUrl}/api/robinhood/auth/disconnect`);
  }

  getDevSyncStatus(): Observable<{ synced: boolean; syncedAt: string | null; positions: number }> {
    return this.http.get<{ synced: boolean; syncedAt: string | null; positions: number }>(`${this.config.apiUrl}/api/dev/sync/status`);
  }

  requestDevSync(): Observable<{ requested: boolean }> {
    return this.http.post<{ requested: boolean }>(`${this.config.apiUrl}/api/dev/request-sync`, {});
  }
}
