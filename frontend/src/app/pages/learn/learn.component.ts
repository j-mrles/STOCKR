import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'app-learn',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './learn.component.html',
  styleUrls: ['./learn.component.scss']
})
export class LearnComponent {
  readonly tradingBasics = [
    {
      title: 'What Are Stocks?',
      content: 'Stocks represent ownership shares in a company. When you buy a stock, you own a small piece of that company. Stock prices change based on supply and demand — if more people want to buy a stock than sell it, the price goes up.'
    },
    {
      title: 'Order Types',
      content: 'A market order buys or sells immediately at the current price. A limit order only executes at your specified price or better. Market orders are simpler but you may get a different price than expected. Limit orders give you price control but may not fill.'
    },
    {
      title: 'Buying vs Selling',
      content: 'Buy (go long) when you think a stock will go up in value. Sell to take profits or cut losses on a stock you own. Your profit or loss is the difference between your buy price and sell price, multiplied by the number of shares.'
    },
    {
      title: 'Understanding P&L',
      content: 'P&L (Profit and Loss) shows how much money you have made or lost. Unrealized P&L is on positions you still hold — it changes with the stock price. Realized P&L is from trades you have closed — it is locked in.'
    },
    {
      title: 'Risk Management',
      content: 'Never invest money you cannot afford to lose. Diversify across multiple stocks to reduce risk. Set a maximum amount per trade and per day. STOCKR enforces guardrails: $500 max per trade and $2,000 per day.'
    },
    {
      title: 'Common Terms',
      content: 'Bull market: prices are rising. Bear market: prices are falling. Volume: number of shares traded. Volatility: how much a price swings. Portfolio: all your investments together. Dividend: cash payment from a company to shareholders.'
    }
  ];

  readonly stockrGuide = [
    {
      title: 'Connecting Robinhood',
      content: 'Go to Settings or Portfolio and click "Connect Robinhood." You will be redirected to Robinhood to log in and authorize STOCKR. Once connected, your real portfolio data, positions, and trade history appear on the dashboard.'
    },
    {
      title: 'How the AI Agent Works',
      content: 'The Trading page has an AI assistant powered by Gemini. It can analyze your portfolio, check stock prices, read market news, and suggest trades. Type natural language like "Should I buy NVDA?" and it will research and respond. It can never execute trades on its own — you always approve or reject.'
    },
    {
      title: 'Safety Guardrails',
      content: 'Every trade goes through server-side safety checks: maximum $500 per single trade, maximum $2,000 total per day, and you can only trade stocks on your watchlist. These limits protect you from large accidental trades. The AI cannot bypass these rules.'
    },
    {
      title: 'Reading the Dashboard',
      content: 'Home shows your portfolio value, watchlist with live prices, and sentiment indicators. Portfolio shows your actual Robinhood holdings with P&L. Analytics shows your position allocation and trade history. News shows the latest financial articles.'
    },
    {
      title: 'Using the Chat',
      content: 'On the Trading page, type questions or commands in the chat. The AI will use your real portfolio and market data to respond. When it suggests a trade, a card appears with details — review the symbol, quantity, and estimated cost before clicking Approve. You can also ask for portfolio analysis, risk assessment, or market research.'
    }
  ];
}
