import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RobinhoodService } from '../../core/robinhood/robinhood.service';

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './settings.component.html',
  styleUrls: ['./settings.component.scss']
})
export class SettingsComponent implements OnInit {
  private readonly robinhoodService = inject(RobinhoodService);

  readonly isConnected = signal(false);
  readonly isLoading = signal(true);
  readonly isDevMode = signal(false);
  readonly devSynced = signal(false);
  readonly devSyncPositions = signal(0);

  ngOnInit(): void {
    this.checkStatus();
    this.checkDevSync();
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
    this.robinhoodService.getDevSyncStatus().subscribe({
      next: (status) => {
        this.isDevMode.set(true);
        this.devSynced.set(status.synced);
        this.devSyncPositions.set(status.positions);
      },
      error: () => this.isDevMode.set(false)
    });
  }

  connectRobinhood(): void {
    this.robinhoodService.getLoginUrl().subscribe({
      next: (response) => {
        window.location.href = response.url;
      },
      error: (err) => console.error('Failed to get login URL:', err)
    });
  }

  disconnectRobinhood(): void {
    this.robinhoodService.disconnect().subscribe({
      next: () => this.isConnected.set(false),
      error: (err) => console.error('Failed to disconnect:', err)
    });
  }
}
