import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { map } from 'rxjs';

import { FeatureFlagsService } from '../features/feature-flags.service';

export const portfolioDashboardGuard: CanMatchFn = () => {
  const router = inject(Router);

  return inject(FeatureFlagsService).portfolioDashboardEnabled$.pipe(
    map(enabled => enabled ? true : router.createUrlTree(['/submission-list'])),
  );
};
