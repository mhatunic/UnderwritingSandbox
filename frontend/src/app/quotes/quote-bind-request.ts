import { SarajevoDate } from '../sarajevo-date';
import { Feedback } from '../ui';
import { EnglishMessage } from '../english-message';
import { RouterLink } from '@angular/router';
import { SubmissionService } from '../submissions/submission.service';
import { Component, computed, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, expand, finalize, of, Subject, switchMap, tap, timeout, timer } from 'rxjs';

import { BindRequest, BindRequestService, BindStatus } from './bind-request.service';

@Component({
  imports: [SarajevoDate, Feedback, EnglishMessage, RouterLink],
  selector: 'app-quote-bind-request',
  templateUrl: './quote-bind-request.html',
})
export class QuoteBindRequest implements OnInit {
  private readonly submissions = inject(SubmissionService);
  protected readonly policyId = signal<number | null>(null);
  private readonly service = inject(BindRequestService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly trackRequest = new Subject<BindRequest>();

  readonly submissionId = input.required<number>();
  readonly quoteId = input.required<number>();
  readonly optionId = input.required<number>();
  readonly blockedReason = input.required<string | null>();
  readonly requestChanged = output<BindRequest | null>();

  private readonly currentRequest = signal<BindRequest | null>(null);
  readonly request = this.currentRequest.asReadonly();

  protected readonly loading = signal(true);
  protected readonly submitting = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly canRequest = computed(() => {
    const request = this.request();
    return !this.blockedReason() && !this.loading() && !this.loadFailed() && !this.submitting()
      && (request === null || request.status === 'Rejected');
  });
  protected readonly labels: Record<BindStatus, string> = {
    Requested: 'Requested',
    Checking: 'Checking',
    Bound: 'Bound',
    Rejected: 'Rejected',
  };

  ngOnInit(): void {
    this.trackRequest.pipe(
      switchMap(initial => of(initial).pipe(
        expand(current => current.status === 'Requested' || current.status === 'Checking'
          ? timer(1000).pipe(switchMap(() => this.service.get(current.requestId).pipe(
            timeout(8000),
            tap(() => this.error.set(null)),
            catchError(() => {
              this.error.set('Status unavailable. Retrying the same request.');
              return of(current);
            }),
          )))
          : EMPTY),
      )),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(request => {
      if (request.status === 'Bound') {
        this.submissions.getAuditTrail(this.submissionId()).pipe(
          takeUntilDestroyed(this.destroyRef),
          catchError(() => of([])),
        ).subscribe(entries => {
          const event = entries.find(entry => entry.eventType === 'PolicyBound'
            && entry.payload.bindRequestId === request.requestId
            && (entry.payload.quoteOptionId == null || entry.payload.quoteOptionId === request.quoteOptionId));
          this.policyId.set(event?.payload.policyId ?? null);
        });
      }
      this.currentRequest.set(request);
      this.requestChanged.emit(request);
    });

    this.loadLatest();
  }

  protected reload(): void {
    this.error.set(null);
    this.loadLatest();
  }

  protected submit(): void {
    if (!this.canRequest()) return;

    this.submitting.set(true);
    this.error.set(null);
    this.service.requestBind(this.optionKey()).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.submitting.set(false)),
    ).subscribe({
      next: request => this.trackRequest.next(request),
      error: () => {
        this.error.set('Submission unconfirmed. Checking for an existing request.');
        this.loadLatest();
      },
    });
  }

  private loadLatest(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.policyId.set(null);
    this.service.latest(this.optionKey()).pipe(
      timeout(8000),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loading.set(false)),
    ).subscribe({
      next: ({ request }) => {
        if (request) this.trackRequest.next(request);
        else {
          this.currentRequest.set(null);
          this.requestChanged.emit(null);
        }
        if (this.error()) this.error.set(request
          ? null
          : 'No request found for this option. Try again.');
      },
      error: () => {
        this.loadFailed.set(true);
        this.error.set('Bind request status unavailable.');
      },
    });
  }

  private optionKey() {
    return { submissionId: this.submissionId(), quoteId: this.quoteId(), optionId: this.optionId() };
  }
}
