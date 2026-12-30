import { Icon } from './ui';
import { AsyncPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet, Router, NavigationEnd } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { FeatureFlagsService } from './features/feature-flags.service';

interface HealthResponse { status: string; service: string; }
type HealthState =
  | { kind: 'loading' }
  | { kind: 'success'; response: HealthResponse }
  | { kind: 'error' };

@Component({
  selector: 'app-root',
  imports: [Icon, AsyncPipe, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly expanded = signal(false);
  protected readonly title = 'Underwriting Controls Sandbox';
  protected readonly portfolioDashboardEnabled$ = inject(FeatureFlagsService).portfolioDashboardEnabled$;
  protected readonly health = signal<HealthState>({ kind: 'loading' });

  private readonly router = inject(Router);
  protected readonly submissionActive = signal(false);

  ngOnInit(): void {
    this.router.events.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(event => {
      if (event instanceof NavigationEnd) {
        this.submissionActive.set(event.urlAfterRedirects.startsWith('/submissions/'));
        this.expanded.set(false);
      }
    });
    this.http.get<HealthResponse>('/health')
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: response => this.health.set({ kind: 'success', response }),
        error: () => this.health.set({ kind: 'error' }),
      });
  }
}
