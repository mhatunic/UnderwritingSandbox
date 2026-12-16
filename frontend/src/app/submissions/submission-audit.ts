import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, combineLatest, map, of, startWith, Subject, switchMap } from 'rxjs';

import { SubmissionAuditEntry } from './submission-audit-entry';
import { SubmissionService } from './submission.service';

type AuditState =
  | { kind: 'loading' }
  | { kind: 'error' }
  | { kind: 'ready'; entries: SubmissionAuditEntry[] };

@Component({
  selector: 'app-submission-audit',
  imports: [DatePipe, DecimalPipe, NgTemplateOutlet],
  templateUrl: './submission-audit.html',
  styleUrls: ['../app.css', './submission-audit.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SubmissionAudit {
  private readonly service = inject(SubmissionService);
  private readonly refreshRequested = new Subject<void>();
  readonly submissionId = input.required<number>();

  protected readonly state = toSignal(combineLatest([
    toObservable(this.submissionId),
    this.refreshRequested.pipe(startWith(undefined)),
  ]).pipe(
    switchMap(([id]) => this.service.getAuditTrail(id).pipe(
      map((entries): AuditState => ({ kind: 'ready', entries })),
      startWith<AuditState>({ kind: 'loading' }),
      catchError(() => of<AuditState>({ kind: 'error' })),
    )),
  ), { initialValue: { kind: 'loading' } as AuditState });

  protected readonly eventLabels = new Map([
    ['SubmissionCreated', 'Submission kreiran'],
    ['QuoteIssued', 'Ponuda kreirana'],
    ['ControlsEvaluated', 'Kontrole izvršene'],
    ['PolicyBound', 'Polisa izdata'],
  ]);

  protected refresh(): void {
    this.refreshRequested.next();
  }
}
