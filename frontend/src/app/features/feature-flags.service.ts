import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, of, shareReplay, timeout } from 'rxjs';

interface FeatureFlags {
  portfolioDashboardEnabled: boolean;
}

@Injectable({ providedIn: 'root' })
export class FeatureFlagsService {
  private readonly http = inject(HttpClient);

  readonly portfolioDashboardEnabled$ = this.http.get<FeatureFlags | null>('/api/features').pipe(
    timeout(5_000),
    map(features => features?.portfolioDashboardEnabled === true),
    catchError(() => of(false)),
    shareReplay({ bufferSize: 1, refCount: false }),
  );
}
