import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Submission } from './submission';
import { SubmissionService } from './submission.service';

type SubmissionState =
  | { kind: 'loading' }
  | { kind: 'success'; submissions: Submission[] }
  | { kind: 'error' };

@Component({
  selector: 'app-submission-list',
  imports: [RouterLink],
  templateUrl: './submission-list.html',
  styleUrls: ['../app.css', './submission-list.css'],
})
export class SubmissionListPage implements OnInit {
  private readonly service = inject(SubmissionService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly createdId = Number(this.route.snapshot.queryParamMap.get('created'));
  protected readonly submissionState = signal<SubmissionState>({ kind: 'loading' });
  protected readonly createdSubmissionVisible = computed(() => {
    const state = this.submissionState();
    return state.kind === 'success' && state.submissions.some(s => s.id === this.createdId);
  });

  ngOnInit(): void {
    this.service.getAll().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: submissions => this.submissionState.set({ kind: 'success', submissions }),
      error: () => this.submissionState.set({ kind: 'error' }),
    });
  }

  protected openDetails(id: number): void {
    void this.router.navigate(['/submissions', id]);
  }
}
