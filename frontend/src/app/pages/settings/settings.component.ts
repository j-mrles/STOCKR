import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subscription, interval } from 'rxjs';
import { RobinhoodService } from '../../core/robinhood/robinhood.service';
import { APP_CONFIG } from '../../core/config/app.config';

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './settings.component.html',
  styleUrls: ['./settings.component.scss']
})
export class SettingsComponent implements OnInit, OnDestroy {
  private readonly robinhoodService = inject(RobinhoodService);
  private readonly config = inject(APP_CONFIG);
  private pollSub?: Subscription;

  readonly isConnected = signal(false);
  readonly isLoading = signal(true);
  readonly isDevMode = signal(false);
  readonly devSynced = signal(false);
  readonly devSyncPositions = signal(0);
  readonly isWaitingForSync = signal(false);

  // Login form state
  readonly showLoginForm = signal(false);
  readonly showMfaForm = signal(false);
  readonly isLoggingIn = signal(false);
  readonly loginError = signal<string | null>(null);
  readonly loginMessage = signal<string | null>(null);
  username = '';
  password = '';
  mfaCode = '';

  ngOnInit(): void {
    this.checkStatus();
    this.checkDevSync();
  }

  ngOnDestroy(): void {
    this.pollSub?.unsubscribe();
  }

  private checkStatus(): void {
    this.robinhoodService.getAuthStatus().subscribe({
      next: (status) => {
        this.isConnected.set(status.connected);
        this.isLoading.set(false);
      },
      error: () => this.isLoading.set(false)
    });
  }

  private checkDevSync(): void {
    // Dev sync endpoints only exist when the API runs locally in Development.
    if (!/^https?:\/\/(localhost|127\.0\.0\.1)(:|\/|$)/.test(this.config.apiUrl)) {
      this.isDevMode.set(false);
      return;
    }
    this.robinhoodService.getDevSyncStatus().subscribe({
      next: (status) => {
        this.isDevMode.set(true);
        this.devSynced.set(status.synced);
        this.devSyncPositions.set(status.positions);
      },
      error: () => this.isDevMode.set(false)
    });
  }

  openLoginForm(): void {
    this.showLoginForm.set(true);
    this.loginError.set(null);
    this.loginMessage.set(null);
  }

  cancelLogin(): void {
    this.showLoginForm.set(false);
    this.showMfaForm.set(false);
    this.username = '';
    this.password = '';
    this.mfaCode = '';
    this.loginError.set(null);
    this.loginMessage.set(null);
  }

  submitLogin(): void {
    if (!this.username || !this.password) return;

    this.isLoggingIn.set(true);
    this.loginError.set(null);

    this.robinhoodService.login(this.username, this.password).subscribe({
      next: (result) => {
        this.isLoggingIn.set(false);
        if (result.success) {
          this.isConnected.set(true);
          this.showLoginForm.set(false);
          this.loginMessage.set('Connected to Robinhood!');
          this.username = '';
          this.password = '';
        } else if (result.challengeType === 'mfa_required' || result.challengeType === 'verification_required') {
          this.showMfaForm.set(true);
          this.loginMessage.set(result.message);
        } else {
          this.loginError.set(result.message ?? 'Login failed.');
        }
      },
      error: (err) => {
        this.isLoggingIn.set(false);
        this.loginError.set('Connection error. Please try again.');
      }
    });
  }

  submitMfa(): void {
    if (!this.mfaCode) return;

    this.isLoggingIn.set(true);
    this.loginError.set(null);

    this.robinhoodService.submitMfa(this.username, this.password, this.mfaCode).subscribe({
      next: (result) => {
        this.isLoggingIn.set(false);
        if (result.success) {
          this.isConnected.set(true);
          this.showLoginForm.set(false);
          this.showMfaForm.set(false);
          this.loginMessage.set('Connected to Robinhood!');
          this.username = '';
          this.password = '';
          this.mfaCode = '';
        } else {
          this.loginError.set(result.message ?? 'MFA verification failed.');
        }
      },
      error: () => {
        this.isLoggingIn.set(false);
        this.loginError.set('Connection error. Please try again.');
      }
    });
  }

  connectViaClaude(): void {
    this.robinhoodService.requestDevSync().subscribe({
      next: () => {
        this.isWaitingForSync.set(true);
        this.startPolling();
      },
      error: (err) => console.error('Failed to request sync:', err)
    });
  }

  private startPolling(): void {
    this.pollSub?.unsubscribe();
    this.pollSub = interval(2000).subscribe(() => {
      this.robinhoodService.getDevSyncStatus().subscribe({
        next: (status) => {
          if (status.synced) {
            this.devSynced.set(true);
            this.devSyncPositions.set(status.positions);
            this.isWaitingForSync.set(false);
            this.pollSub?.unsubscribe();
          }
        }
      });
    });
  }

  disconnectRobinhood(): void {
    this.robinhoodService.disconnect().subscribe({
      next: () => {
        this.isConnected.set(false);
        this.loginMessage.set(null);
      },
      error: (err) => console.error('Failed to disconnect:', err)
    });
  }
}
