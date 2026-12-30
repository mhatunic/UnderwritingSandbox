import { ControlName } from '../control-name';
import { Feedback, DecisionPanel, Workflow, Status, Breadcrumb, ControlTable } from '../ui';
import { EnglishMessage } from '../english-message';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, forkJoin, map, Observable, of, startWith, Subject, switchMap } from 'rxjs';

import { Submission } from './submission';
import { SubmissionAudit } from './submission-audit';
import { SubmissionControlCheck, SubmissionControls, visibleControlChecks } from './submission-controls';
import { SubmissionService } from './submission.service';
import { RiskLocationEditor } from './risk-location-editor';
import { SanctionsReviewState } from './sanctions-hit';
import { SanctionsReview } from './sanctions-review';
import { BindRequest } from '../quotes/bind-request.service';
import { CreateQuote } from '../quotes/create-quote';

type DetailState =
  | { kind: 'loading' }
  | { kind: 'not-found' }
  | { kind: 'error' }
  | {
      kind: 'success';
      submission: Submission;
      controls: SubmissionControls | null;
      nbiCustomerCheck: SubmissionControlCheck | null;
      sanctionsReview: SanctionsReviewState | null;
    };

@Component({
  selector: 'app-submission-detail',
  imports: [ControlName, Feedback, EnglishMessage, DecisionPanel, Workflow, Status, Breadcrumb, ControlTable, RouterLink, CurrencyPipe, RiskLocationEditor, SanctionsReview, CreateQuote, SubmissionAudit],
  templateUrl: './submission-detail.html',
})
export class SubmissionDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly service = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshRequested = new Subject<void>();
  protected readonly state = signal<DetailState>({ kind: 'loading' });
  private readonly params = toSignal(this.route.paramMap, { requireSync: true });
  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });
  protected readonly phase = computed(() => {
    const phase = this.params().get('phase');
    return phase === 'quotes' || phase === 'bind' || phase === 'audit' ? phase : 'overview';
  });
  protected readonly quoteBlockedReason = computed(() => {
    const detail = this.state();
    if (detail.kind !== 'success' || !detail.controls)
      return 'Quote controls unavailable. Refresh controls and try again.';
    return detail.controls.overallStatus === 'Failed'
      ? 'Quote blocked. Resolve failed controls first.'
      : null;
  });

  protected readonly bindRequest = signal<BindRequest | null>(null);
  protected readonly bindStatus = computed(() => {
    if (!this.query().has('option')) return 'Select option';
    const request = this.bindRequest();
    if (!request || request.quoteOptionId !== Number(this.query().get('option')))
      return 'Check the selected option';
    return { Requested: 'Requested', Checking: 'Checking', Bound: 'Policy issued',
      Rejected: 'Rejected' }[request.status];
  });
  protected readonly editingLocations = signal(false);
  protected readonly checks = computed(() => {
    const detail = this.state();
    return detail.kind === 'success' ? visibleControlChecks(detail.controls?.checks ?? []) : [];
  });
  protected readonly locationChecks = computed(() => {
    const byLocation = new Map<number, SubmissionControlCheck[]>();
    for (const check of this.checks()) {
      if (check.riskLocationId == null) continue;

      const matches = byLocation.get(check.riskLocationId);
      if (matches) matches.push(check);
      else byLocation.set(check.riskLocationId, [check]);
    }
    return byLocation;
  });

  ngOnInit(): void {
    this.route.paramMap.pipe(
      map(params => params.get('id')),
      distinctUntilChanged(),
      switchMap((rawId): Observable<DetailState> => {
        this.editingLocations.set(false);
        this.bindRequest.set(null);
        const id = Number(rawId);
        if (rawId === null || !/^\d+$/.test(rawId) || !Number.isSafeInteger(id) || id <= 0) {
          return of({ kind: 'not-found' });
        }

        return this.refreshRequested.pipe(
          startWith(undefined),
          switchMap(() => this.loadDetail(id)),
        );
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe((state) => this.state.set(state));
  }

  protected wasCreated(id: number): boolean {
    return this.route.snapshot.queryParamMap.get('created') === String(id);
  }

  protected reloadDetail(): void {
    this.editingLocations.set(false);
    this.refreshRequested.next();
  }

  private loadDetail(id: number): Observable<DetailState> {
    return forkJoin({
      submission: this.service.getById(id),
      controls: this.service.getControls(id).pipe(catchError(() => of(null))),
      sanctionsReview: this.service.getSanctionsReview(id).pipe(catchError(() => of(null))),
      nbiCustomerCheck: this.service.getControls(id, 'NBI').pipe(
        map((report) => report.checks.find((check) => check.code === 'CUSTOMER_VALIDATION') ?? null),
        catchError(() => of(null)),
      ),
    }).pipe(
      map((detail): DetailState => ({ kind: 'success', ...detail })),
      startWith<DetailState>({ kind: 'loading' }),
      catchError((error: HttpErrorResponse) =>
        of<DetailState>({ kind: error.status === 404 ? 'not-found' : 'error' }),
      ),
    );
  }
}
