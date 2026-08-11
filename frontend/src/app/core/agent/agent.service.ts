import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

export interface TradeProposal {
  symbol: string;
  side: string;
  quantity: number;
  estimatedCost: number;
}

export interface AgentResponse {
  message: string;
  tradeProposal: TradeProposal | null;
}

export interface TradeSuggestion {
  symbol: string;
  action: string;
  reasoning: string;
  estimatedAmount: number;
}

export interface TradeRequest {
  symbol: string;
  side: string;
  quantity: number;
  type: string;
  limitPrice?: number;
}

export interface TradeResult {
  status: string;
  symbol: string;
  side: string;
  quantity: number;
  message: string;
}

@Injectable({ providedIn: 'root' })
export class AgentService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  chat(message: string): Observable<AgentResponse> {
    return this.http.post<AgentResponse>(`${this.config.apiUrl}/api/agent/chat`, { message });
  }

  getSuggestions(): Observable<TradeSuggestion[]> {
    return this.http.get<TradeSuggestion[]>(`${this.config.apiUrl}/api/agent/suggestions`);
  }

  executeTrade(trade: TradeRequest): Observable<TradeResult> {
    return this.http.post<TradeResult>(`${this.config.apiUrl}/api/agent/execute-trade`, trade);
  }
}
