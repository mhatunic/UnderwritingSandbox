import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';

import { notWhitespaceOnly } from './risk-location-form';
import { SanctionsHit } from './sanctions-hit';
import { SubmissionService } from './submission.service';

@Component({
  selector: 'app-sanctions-review',
  imports: [ReactiveFormsModule],
  templateUrl: './sanctions-review.html',
  styleUrls: ['../app.css', './submission-detail.css'],
})
export class SanctionsReview {
  private readonly service = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);

  readonly submissionId = input.required<number>();
  readonly hits = input.required<SanctionsHit[]>();
  readonly saved = output<void>();
  protected readonly activeHit = signal<SanctionsHit | null>(null);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly maxReasonLength = 500;
  protected readonly reason = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, notWhitespaceOnly, Validators.maxLength(this.maxReasonLength)],
  });

  protected openReview(hit: SanctionsHit): void {
    this.reason.reset();
    this.error.set('');
    this.activeHit.set(hit);
  }

  protected resolve(): void {
    const hit = this.activeHit();
    if (!hit || this.saving()) return;
    if (this.reason.invalid) {
      this.reason.markAsTouched();
      return;
    }

    this.error.set('');
    this.saving.set(true);
    this.service.resolveSanctionsHit(this.submissionId(), hit, this.reason.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: () => {
          this.saving.set(false);
          this.activeHit.set(null);
          this.saved.emit();
        },
        error: (error: HttpErrorResponse) => {
          this.saving.set(false);
          this.error.set(error.status === 404
            ? 'Podudaranje više nije dostupno. Osvježi stranicu.'
            : 'Odluka nije sačuvana. Pokušaj ponovo.');
        },
      });
  }
}
