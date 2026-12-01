import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, forkJoin, map, Observable, of, startWith, Subject, switchMap } from 'rxjs';

import { Submission } from './submission';
import { SubmissionControlCheck, SubmissionControls } from './submission-controls';
import { SubmissionService } from './submission.service';
import { RiskLocationEditor } from './risk-location-editor';
import { SanctionsReviewState } from './sanctions-hit';
import { SanctionsReview } from './sanctions-review';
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
  imports: [RouterLink, RiskLocationEditor, SanctionsReview, CreateQuote],
  templateUrl: './submission-detail.html',
  styleUrls: ['../app.css', './submission-detail.css'],
})
export class SubmissionDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly service = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshRequested = new Subject<void>();
  protected readonly state = signal<DetailState>({ kind: 'loading' });
  protected readonly editingLocations = signal(false);
  protected readonly ragLabels: Record<SubmissionControlCheck['status'], string> = {
    Passed: 'Green',
    Amber: 'Amber',
    Failed: 'Red',
    NotApplicable: 'Not applicable',
  };
  private readonly checks = computed(() => {
    const detail = this.state();
    return detail.kind === 'success' ? detail.controls?.checks ?? [] : [];
  });
  protected readonly submissionChecks = computed(() =>
    this.checks().filter((check) => check.riskLocationId == null));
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
      switchMap((params): Observable<DetailState> => {
        this.editingLocations.set(false);
        const rawId = params.get('id');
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
