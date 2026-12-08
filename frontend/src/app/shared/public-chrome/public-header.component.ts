import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

export const PUBLIC_NAV = [
  { label: 'Features', path: '/features' },
  { label: 'AI Engine', path: '/ai-engine' },
  { label: 'Metrics', path: '/metrics' },
] as const;

/** Logged-out header shared by Landing, Features, AI Engine and Metrics. */
@Component({
  standalone: true,
  selector: 'app-public-header',
  templateUrl: './public-header.component.html',
  styleUrls: ['./public-header.component.scss'],
  imports: [CommonModule, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PublicHeaderComponent {
  readonly nav = PUBLIC_NAV;
  readonly mobileMenuOpen = signal(false);

  toggleMenu(): void {
    this.mobileMenuOpen.update(open => !open);
  }

  closeMenu(): void {
    this.mobileMenuOpen.set(false);
  }
}
