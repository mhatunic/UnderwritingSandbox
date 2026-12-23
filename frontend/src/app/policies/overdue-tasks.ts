import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, map, of, startWith, Subject, switchMap } from 'rxjs';

import { OverduePostBindTask, policyTaskLabels, PolicyService } from './policy.service';

type OverdueTasksState =
  | { kind: 'loading' }
  | { kind: 'error' }
  | { kind: 'ready'; tasks: OverduePostBindTask[] };

@Component({
  selector: 'app-overdue-tasks',
  imports: [DatePipe, RouterLink],
  templateUrl: './overdue-tasks.html',
  styleUrls: ['../app.css', './overdue-tasks.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OverdueTasksPage {
  private readonly service = inject(PolicyService);
  private readonly refreshRequested = new Subject<void>();

  protected readonly taskLabels = policyTaskLabels;

  protected readonly state = toSignal(this.refreshRequested.pipe(
    startWith(undefined),
    switchMap(() => this.service.getOverdueTasks().pipe(
      map((tasks): OverdueTasksState => ({ kind: 'ready', tasks })),
      startWith<OverdueTasksState>({ kind: 'loading' }),
      catchError(() => of<OverdueTasksState>({ kind: 'error' })),
    )),
  ), { requireSync: true });

  protected refresh(): void {
    this.refreshRequested.next();
  }
}
