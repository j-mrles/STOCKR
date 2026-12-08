import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Logged-out footer shared by Landing, Features, AI Engine and Metrics. */
@Component({
  standalone: true,
  selector: 'app-public-footer',
  template: `
    <footer class="lp-footer">
      <div class="lp-footer-inner">
        <span>&copy; 2026 STOCKR · Built by <a href="https://galaxylabs.net" target="_blank" rel="noopener">GalaxyLabs</a></span>
        <span class="lp-legal">
          <a href="#">Privacy Policy</a>
          <a href="#">Terms of Service</a>
          <a href="#">Disclaimer</a>
        </span>
      </div>
    </footer>
  `,
  styles: [`
    :host { display: block; }

    .lp-footer {
      border-top: 1px solid var(--line-on-green);
    }

    .lp-footer-inner {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      max-width: 1200px;
      margin: 0 auto;
      padding: 24px;
      color: var(--fg-2);
      font-size: 14px;
      line-height: 1.4;
    }

    .lp-footer-inner a {
      color: var(--fg-2);
      text-decoration: underline;
    }

    .lp-legal {
      display: flex;
      flex-wrap: wrap;
      gap: 24px;
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PublicFooterComponent {}
