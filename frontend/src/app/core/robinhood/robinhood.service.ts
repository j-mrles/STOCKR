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
}
