import { Component, inject, OnInit, signal, ElementRef, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  AgentService,
  AgentResponse,
  TradeSuggestion,
  TradeProposal
} from '../../core/agent/agent.service';

interface ChatMessage {
  role: 'user' | 'assistant';
  content: string;
  tradeProposal?: TradeProposal;
  tradeStatus?: 'pending' | 'approved' | 'rejected' | 'executed' | 'failed';
}

@Component({
  selector: 'app-trading',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './trading.component.html',
  styleUrls: ['./trading.component.scss']
})
export class TradingComponent implements OnInit {
  private readonly agentService = inject(AgentService);
  @ViewChild('chatContainer') chatContainer!: ElementRef;

  readonly messages = signal<ChatMessage[]>([]);
  readonly suggestions = signal<TradeSuggestion[]>([]);
  readonly isTyping = signal(false);
  readonly isSuggestionsLoading = signal(true);
  chatInput = '';

  ngOnInit(): void {
    this.loadSuggestions();
  }

  private loadSuggestions(): void {
    this.isSuggestionsLoading.set(true);
    this.agentService.getSuggestions().subscribe({
      next: (s) => {
        this.suggestions.set(s);
        this.isSuggestionsLoading.set(false);
      },
      error: () => this.isSuggestionsLoading.set(false)
    });
  }

  sendMessage(): void {
    const msg = this.chatInput.trim();
    if (!msg) return;

    this.messages.update(m => [...m, { role: 'user', content: msg }]);
    this.chatInput = '';
    this.isTyping.set(true);
    this.scrollToBottom();

    this.agentService.chat(msg).subscribe({
      next: (response) => {
        this.messages.update(m => [...m, {
          role: 'assistant',
          content: response.message,
          tradeProposal: response.tradeProposal ?? undefined,
          tradeStatus: response.tradeProposal ? 'pending' : undefined
        }]);
        this.isTyping.set(false);
        this.scrollToBottom();
      },
      error: () => {
        this.messages.update(m => [...m, {
          role: 'assistant',
          content: 'Sorry, I encountered an error. Please try again.'
        }]);
        this.isTyping.set(false);
      }
    });
  }

  approveTrade(messageIndex: number): void {
    const msg = this.messages()[messageIndex];
    if (!msg.tradeProposal) return;

    this.messages.update(m => {
      const updated = [...m];
      updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'approved' };
      return updated;
    });

    this.agentService.executeTrade({
      symbol: msg.tradeProposal.symbol,
      side: msg.tradeProposal.side,
      quantity: msg.tradeProposal.quantity,
      type: 'market'
    }).subscribe({
      next: () => {
        this.messages.update(m => {
          const updated = [...m];
          updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'executed' };
          return updated;
        });
      },
      error: () => {
        this.messages.update(m => {
          const updated = [...m];
          updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'failed' };
          return updated;
        });
      }
    });
  }

  rejectTrade(messageIndex: number): void {
    this.messages.update(m => {
      const updated = [...m];
      updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'rejected' };
      return updated;
    });
  }

  approveSuggestion(suggestion: TradeSuggestion): void {
    const msg = `I want to ${suggestion.action} about $${suggestion.estimatedAmount} of ${suggestion.symbol}`;
    this.chatInput = msg;
    this.sendMessage();
    this.suggestions.update(s => s.filter(x => x !== suggestion));
  }

  dismissSuggestion(suggestion: TradeSuggestion): void {
    this.suggestions.update(s => s.filter(x => x !== suggestion));
  }

  refreshSuggestions(): void {
    this.loadSuggestions();
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.sendMessage();
    }
  }

  private scrollToBottom(): void {
    setTimeout(() => {
      if (this.chatContainer) {
        this.chatContainer.nativeElement.scrollTop = this.chatContainer.nativeElement.scrollHeight;
      }
    }, 50);
  }
}
