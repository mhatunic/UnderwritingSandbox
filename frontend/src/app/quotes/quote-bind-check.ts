import { NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { SubmissionControls } from '../submissions/submission-controls';
import { SubmissionService } from '../submissions/submission.service';

type BindCheckState =
  | { kind: 'idle' | 'loading' | 'error' }
  | { kind: 'success'; report: SubmissionControls };

@Component({
  selector: 'app-quote-bind-check',
  imports: [NgTemplateOutlet],
  templateUrl: './quote-bind-check.html',
  styleUrls: ['../app.css', './quote-bind-check.css'],
})
export class QuoteBindCheck {
  private readonly submissions = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);

  readonly submissionId = input.required<number>();
  readonly quoteId = input.required<number>();
  protected readonly state = signal<BindCheckState>({ kind: 'idle' });

  protected check(): void {
    if (this.state().kind === 'loading') return;

    this.state.set({ kind: 'loading' });
    this.submissions.getControls(this.submissionId(), 'Bind', this.quoteId())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => this.state.set({ kind: 'success', report }),
        error: () => this.state.set({ kind: 'error' }),
      });
  }
}
