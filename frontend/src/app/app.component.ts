import { NgFor, NgIf, NgClass, NgSwitch, NgSwitchCase } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  ViewChild,
  inject,
  computed,
  signal
} from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet, NavigationEnd } from '@angular/router';
import { filter, map } from 'rxjs/operators';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { AuthService } from './core/auth/auth.service';

export interface AppTab {
  label: string;
  path: string;
  icon: 'home' | 'trading' | 'approvals' | 'portfolio' | 'news';
  center: boolean;
}

/** Logged-out marketing pages render their own header/footer, so the app shell hides its chrome. */
const PUBLIC_PAGES = new Set(['/', '/features', '/ai-engine', '/metrics']);
const isPublicPage = (url: string): boolean => PUBLIC_PAGES.has(url.split(/[?#]/)[0]);

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, NgFor, NgIf, NgClass, NgSwitch, NgSwitchCase],
  templateUrl: './app.component.html',
  styleUrls: ['./app.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class AppComponent {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  readonly isAuthenticated = this.authService.isAuthenticated;

  readonly isLandingPage = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map(e => isPublicPage(e.urlAfterRedirects))
    ),
    { initialValue: isPublicPage(this.router.url) }
  );

  readonly links = computed(() => {
    if (this.isAuthenticated()) {
      return [
        { label: 'Home', path: '/home' },
        { label: 'Approvals', path: '/approvals' },
        { label: 'Portfolio', path: '/portfolio' },
        { label: 'Trading', path: '/trading' },
        { label: 'News', path: '/news' },
        { label: 'Analytics', path: '/analytics' },
        { label: 'Learn', path: '/learn' }
      ];
    }
    return [{ label: 'Login', path: '/login' }];
  });

  // Viewport >= 1024px. Exactly one of the desktop nav and the tab bar is in the DOM at a time,
  // so `nav >> text=Approvals` matches a single visible link at every width.
  readonly isDesktop = signal(true);

  constructor() {
    if (typeof window !== 'undefined' && typeof window.matchMedia === 'function') {
      const mq = window.matchMedia('(min-width: 1024px)');
      this.isDesktop.set(mq.matches);
      const onChange = (e: MediaQueryListEvent) => this.isDesktop.set(e.matches);
      mq.addEventListener('change', onChange);
      inject(DestroyRef).onDestroy(() => mq.removeEventListener('change', onChange));
    }

    // The account menu closes on every navigation
    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        takeUntilDestroyed()
      )
      .subscribe(() => this.closeMobileMenu());
  }

  @ViewChild('accountTrigger') private accountTrigger?: ElementRef<HTMLButtonElement>;
  @ViewChild('accountMenu') private accountMenu?: ElementRef<HTMLElement>;

  // Escape closes the account menu and returns focus to its trigger
  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (!this.mobileMenuOpen()) return;
    this.closeMobileMenu();
    this.accountTrigger?.nativeElement.focus();
  }

  // Outside click closes it; the wrapper holds both trigger and popover, so the toggle click is "inside"
  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.mobileMenuOpen()) return;
    const wrapper = this.accountMenu?.nativeElement;
    if (wrapper && event.target instanceof Node && wrapper.contains(event.target)) return;
    this.closeMobileMenu();
  }

  // Phone and tablet bottom tab bar (< 1024px). Approvals is the raised center tab.
  readonly tabs: readonly AppTab[] = [
    { label: 'Home', path: '/home', icon: 'home', center: false },
    { label: 'Trading', path: '/trading', icon: 'trading', center: false },
    { label: 'Approvals', path: '/approvals', icon: 'approvals', center: true },
    { label: 'Portfolio', path: '/portfolio', icon: 'portfolio', center: false },
    { label: 'News', path: '/news', icon: 'news', center: false }
  ];

  // Mobile menu
  readonly mobileMenuOpen = signal(false);

  // Search functionality
  readonly searchQuery = signal('');
  readonly isSearchOpen = signal(false);
  readonly searchResults = signal<string[]>([]);
  readonly searchFocused = signal(false);
  readonly searchNoMatch = computed(
    () => this.searchQuery().trim().length > 0 && this.searchResults().length === 0
  );

  private readonly allStocks = [
    'AAPL', 'MSFT', 'GOOGL', 'AMZN', 'NVDA', 'TSLA', 'META', 'BRK.B', 'UNH', 'JNJ',
    'V', 'WMT', 'PG', 'JPM', 'MA', 'DIS', 'HD', 'PYPL', 'BAC', 'CMCSA',
    'NFLX', 'ADBE', 'INTC', 'PFE', 'KO', 'NKE', 'XOM', 'CSCO', 'TMO', 'COST',
    'AVGO', 'PEP', 'TMUS', 'ABBV', 'DHR', 'ABT', 'MRK', 'MCD', 'ACN', 'CRM'
  ];

  onSearchInput(value: string): void {
    this.searchQuery.set(value);
    if (!value || value.length < 1) {
      this.searchResults.set([]);
      return;
    }
    const query = value.toUpperCase();
    const matches = this.allStocks
      .filter(stock => stock.includes(query))
      .slice(0, 10);
    this.searchResults.set(matches);
    this.isSearchOpen.set(matches.length > 0);
  }

  onSearchClick(): void {
    this.isSearchOpen.set(true);
  }

  selectStock(symbol: string): void {
    this.searchQuery.set(symbol);
    this.isSearchOpen.set(false);
    this.searchResults.set([]);
    console.log('Selected stock:', symbol);
  }

  onSearchFocus(): void {
    this.searchFocused.set(true);
  }

  onSearchBlur(): void {
    setTimeout(() => {
      this.isSearchOpen.set(false);
      this.searchFocused.set(false);
    }, 200);
  }

  toggleMobileMenu(): void {
    this.mobileMenuOpen.update(v => !v);
  }

  closeMobileMenu(): void {
    this.mobileMenuOpen.set(false);
  }

  logout(): void {
    this.authService.logout();
    this.mobileMenuOpen.set(false);
    this.router.navigate(['/login']);
  }
}
