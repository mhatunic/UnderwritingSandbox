import { Feedback, Icon, ControlTable } from '../ui';
import { Component, computed, DestroyRef, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, of, startWith, Subject, switchMap } from 'rxjs';

import { SubmissionControls, visibleControlChecks } from '../submissions/submission-controls';
import { SubmissionService } from '../submissions/submission.service';

type BindCheckState =
  | { kind: 'idle' | 'loading' | 'error' }
  | { kind: 'success'; report: SubmissionControls };

@Component({
  selector: 'app-quote-bind-check',
  imports: [Feedback, Icon, ControlTable],
  templateUrl: './quote-bind-check.html',
})
export class QuoteBindCheck implements OnInit {
  private readonly submissions = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly checkRequested = new Subject<void>();

  readonly submissionId = input.required<number>();
  readonly quoteId = input.required<number>();
  readonly quoteOptionId = input.required<number>();
  private readonly checkState = signal<BindCheckState>({ kind: 'idle' });

  readonly state = this.checkState.asReadonly();
  protected readonly checks = computed(() => {
    const state = this.state();
    return state.kind === 'success' ? visibleControlChecks(state.report.checks) : [];
  });

  readonly blockedReason = computed(() => {
    const state = this.state();
    if (state.kind !== 'success') return state.kind === 'error'
      ? 'Bind checks unavailable. Run the checks again.'
      : 'Wait for Bind checks to finish.';
    return state.report.overallStatus === 'Passed'
      ? null
      : 'Bind blocked. Resolve the flagged controls and run checks again.';
  });

  ngOnInit(): void {
    this.checkRequested.pipe(
      switchMap(() => this.submissions.getControls(
        this.submissionId(), 'Bind', this.quoteId(), this.quoteOptionId(),
      ).pipe(
        map((report): BindCheckState => ({ kind: 'success', report })),
        startWith({ kind: 'loading' } as const),
        catchError(() => of({ kind: 'error' } as const)),
      )),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(state => this.checkState.set(state));
    this.checkRequested.next();
  }

  protected check(): void {
    this.checkRequested.next();
  }

  refreshIfChecked(): void {
    if (this.state().kind !== 'idle') this.checkRequested.next();
  }
}
