import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';

import { notWhitespaceOnly } from './risk-location-form';
import { SanctionsHit, SanctionsReviewState } from './sanctions-hit';
import { SubmissionService } from './submission.service';

@Component({
  selector: 'app-sanctions-review',
  imports: [ReactiveFormsModule, DatePipe],
  templateUrl: './sanctions-review.html',
  styleUrls: ['../app.css', './submission-detail.css'],
})
export class SanctionsReview {
  private readonly service = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);

  readonly submissionId = input.required<number>();
  readonly review = input.required<SanctionsReviewState>();
  readonly saved = output<void>();
  protected readonly hasOpenHits = computed(() => this.review().hits.some((hit) => hit.reviewedAt === null));
  protected readonly activeHit = signal<SanctionsHit | null>(null);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly attestationError = signal('');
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

  protected attest(): void {
    const review = this.review();
    if (this.saving() || this.hasOpenHits() || review.attestedAt) return;

    this.attestationError.set('');
    this.saving.set(true);
    this.service.attestSanctions(this.submissionId(), review.snapshot)
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: () => {
          this.saving.set(false);
          this.saved.emit();
        },
        error: (error: HttpErrorResponse) => {
          this.saving.set(false);
          this.attestationError.set(error.status === 409
            ? 'Osvježi sanctions provjeru prije potvrde.'
            : 'Potvrda nije sačuvana. Pokušaj ponovo.');
        },
      });
  }
}
