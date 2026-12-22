import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { catchError, map, of, startWith, Subject, switchMap } from 'rxjs';

import { IssuedPolicy, policyTaskLabels, PolicyService } from './policy.service';

type PolicyListState =
  | { kind: 'loading' }
  | { kind: 'error' }
  | { kind: 'ready'; policies: IssuedPolicy[] };

@Component({
  selector: 'app-policy-list',
  imports: [DatePipe, DecimalPipe, RouterLink],
  templateUrl: './policy-list.html',
  styleUrls: ['../app.css', './policy-list.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PolicyListPage {
  private readonly service = inject(PolicyService);
  private readonly router = inject(Router);
  private readonly refreshRequested = new Subject<void>();

  protected readonly taskLabels = policyTaskLabels;

  protected readonly state = toSignal(this.refreshRequested.pipe(
    startWith(undefined),
    switchMap(() => this.service.getIssued().pipe(
      map((policies): PolicyListState => ({ kind: 'ready', policies })),
      startWith<PolicyListState>({ kind: 'loading' }),
      catchError(() => of<PolicyListState>({ kind: 'error' })),
    )),
  ), { requireSync: true });

  protected refresh(): void {
    this.refreshRequested.next();
  }

  protected openDetails(policyId: number): void {
    void this.router.navigate(['/policies', policyId]);
  }
}
