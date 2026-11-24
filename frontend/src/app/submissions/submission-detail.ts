import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, forkJoin, map, Observable, of, startWith, switchMap } from 'rxjs';

import { Submission } from './submission';
import { SubmissionControlCheck, SubmissionControls } from './submission-controls';
import { SubmissionService } from './submission.service';

type DetailState =
  | { kind: 'loading' }
  | { kind: 'not-found' }
  | { kind: 'error' }
  | {
      kind: 'success';
      submission: Submission;
      controls: SubmissionControls | null;
      nbiCustomerCheck: SubmissionControlCheck | null;
    };

@Component({
  selector: 'app-submission-detail',
  imports: [RouterLink],
  templateUrl: './submission-detail.html',
  styleUrls: ['../app.css', './submission-detail.css'],
})
export class SubmissionDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly service = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly state = signal<DetailState>({ kind: 'loading' });

  ngOnInit(): void {
    this.route.paramMap.pipe(
      switchMap((params): Observable<DetailState> => {
        const rawId = params.get('id');
        const id = Number(rawId);
        if (rawId === null || !/^\d+$/.test(rawId) || !Number.isSafeInteger(id) || id <= 0) {
          return of({ kind: 'not-found' });
        }

        return forkJoin({
          submission: this.service.getById(id),
          controls: this.service.getControls(id).pipe(catchError(() => of(null))),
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
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe((state) => this.state.set(state));
  }

  protected wasCreated(id: number): boolean {
    return this.route.snapshot.queryParamMap.get('created') === String(id);
  }
}
