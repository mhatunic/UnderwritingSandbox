import { AsyncPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { FeatureFlagsService } from './features/feature-flags.service';

interface HealthResponse { status: string; service: string; }
type HealthState =
  | { kind: 'loading' }
  | { kind: 'success'; response: HealthResponse }
  | { kind: 'error' };

@Component({
  selector: 'app-root',
  imports: [AsyncPipe, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly title = 'Underwriting Controls Sandbox';
  protected readonly portfolioDashboardEnabled$ = inject(FeatureFlagsService).portfolioDashboardEnabled$;
  protected readonly health = signal<HealthState>({ kind: 'loading' });

  ngOnInit(): void {
    this.http.get<HealthResponse>('/health')
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: response => this.health.set({ kind: 'success', response }),
        error: () => this.health.set({ kind: 'error' }),
      });
  }
}
