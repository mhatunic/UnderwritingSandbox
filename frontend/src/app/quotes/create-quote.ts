import { HttpErrorResponse } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, inject, input, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';

import { CreateQuoteRequest, OverrideRateChangeRequest, Quote, QuoteService } from './quote.service';
import { QuoteBindCheck } from './quote-bind-check';
import { QuoteAuthority } from './quote-authority';
import { QuoteList } from './quote-list';

type QuoteField = Exclude<keyof CreateQuoteRequest, 'isRenewal'>;
type SaveState =
  | { kind: 'idle' | 'saving' }
  | { kind: 'success'; quote: Quote; created: boolean }
  | { kind: 'error'; message: string };
type OverrideState =
  | { kind: 'closed' | 'saving' }
  | { kind: 'editing'; error?: string };

@Component({
  selector: 'app-create-quote',
  imports: [ReactiveFormsModule, DecimalPipe, QuoteBindCheck, QuoteAuthority, QuoteList],
  templateUrl: './create-quote.html',
  styleUrls: ['../app.css', './create-quote.css'],
})
export class CreateQuote {
  private readonly quoteService = inject(QuoteService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly quoteList = viewChild.required(QuoteList);

  readonly submissionId = input.required<number>();
  readonly blockedReason = input.required<string | null>();
  protected readonly state = signal<SaveState>({ kind: 'idle' });
  protected readonly overrideState = signal<OverrideState>({ kind: 'closed' });
  protected readonly overrideCommentMaxLength = 500;
  protected readonly overrideForm = new FormGroup({
    overridePercent: new FormControl<number | null>(null, [Validators.required, Validators.min(-100)]),
    comment: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/\S/), Validators.maxLength(this.overrideCommentMaxLength)],
    }),
  });
  protected readonly form = new FormGroup({
    premium: new FormControl<number | null>(null, [Validators.required, Validators.min(0)]),
    limit: new FormControl<number | null>(null, [Validators.required, Validators.min(0.01)]),
    deductible: new FormControl<number | null>(null, [Validators.required, Validators.min(0)]),
    isRenewal: new FormControl(false, { nonNullable: true }),
    expiringPremium: new FormControl<number | null>(
      { value: null, disabled: true }, [Validators.required, Validators.min(0.01)],
    ),
  });

  constructor() {
    const { isRenewal, expiringPremium } = this.form.controls;
    isRenewal.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((renewal) => {
      if (renewal) {
        expiringPremium.enable();
      } else {
        expiringPremium.reset({ value: null, disabled: true });
      }
    });
  }

  protected submit(): void {
    if (this.blockedReason() || this.state().kind === 'saving' || this.overrideState().kind === 'saving') return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.overrideState.set({ kind: 'closed' });
    this.state.set({ kind: 'saving' });
    this.quoteService.create(this.submissionId(), this.form.getRawValue())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (quote) => {
          this.form.reset();
          this.state.set({ kind: 'success', quote, created: true });
          this.quoteList().awaitProjection(quote);
        },
        error: (error: HttpErrorResponse) => this.showSaveError(error),
      });
  }

  protected openQuote(quote: Quote): void {
    if (this.state().kind === 'saving' || this.overrideState().kind === 'saving') return;
    this.overrideState.set({ kind: 'closed' });
    this.state.set({ kind: 'success', quote, created: false });
  }

  protected startOverride(quote: Quote): void {
    this.overrideForm.reset({
      overridePercent: quote.effectiveRateChangePercent,
      comment: quote.rateChangeOverrideComment ?? '',
    });
    this.overrideState.set({ kind: 'editing' });
  }

  protected cancelOverride(): void {
    this.overrideState.set({ kind: 'closed' });
  }

  protected saveOverride(): void {
    const current = this.state();
    if (current.kind !== 'success' || this.overrideState().kind !== 'editing') return;
    if (this.overrideForm.invalid) {
      this.overrideForm.markAllAsTouched();
      return;
    }

    this.overrideState.set({ kind: 'saving' });
    this.quoteService.overrideRateChange(current.quote.submissionId, current.quote.id, this.overrideForm.getRawValue())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (quote) => {
          this.state.set({ kind: 'success', quote, created: current.created });
          this.quoteList().awaitProjection(quote, true);
          this.overrideState.set({ kind: 'closed' });
        },
        error: (error: HttpErrorResponse) => {
          const fieldErrors = error.status === 400
            ? (error.error as { errors?: Record<string, string[]> } | null)?.errors
            : undefined;
          for (const field of ['overridePercent', 'comment'] as const) {
            const message = fieldErrors?.[field]?.[0];
            if (message) {
              const control = this.overrideForm.controls[field];
              control.setErrors({ server: message });
              control.markAsTouched();
            }
          }
          this.overrideState.set({
            kind: 'editing',
            error: fieldErrors ? 'Provjeri označena polja.'
              : error.error?.message ?? 'Snimanje rate change overridea nije potvrđeno.',
          });
        },
      });
  }

  protected overrideFieldMessage(field: keyof OverrideRateChangeRequest): string | null {
    const control = this.overrideForm.controls[field];
    if (!control.touched || !control.errors) return null;
    if (control.hasError('server')) return control.getError('server');
    if (field === 'overridePercent') {
      return control.hasError('required') ? 'Unesi procenat.' : 'Procenat mora biti najmanje -100.';
    }
    return control.hasError('maxlength') ? 'Komentar može imati najviše 500 znakova.' : 'Unesi razlog za override.';
  }

  protected fieldMessage(field: QuoteField): string | null {
    const control = this.form.controls[field];
    if (!control.touched) return null;
    if (control.hasError('server')) return control.getError('server');
    if (control.hasError('required')) return 'Unesi iznos.';
    if (control.hasError('min')) {
      const minimum = control.getError('min').min;
      return minimum === 0.01 ? 'Iznos mora biti najmanje 0,01.' : 'Iznos ne može biti negativan.';
    }
    return null;
  }

  private showSaveError(error: HttpErrorResponse): void {
    if (error.status === 409) {
      this.state.set({
        kind: 'error',
        message: error.error?.message ?? 'Kreiranje Quotea je blokirano. Osvježi detalje i pregledaj kontrole.',
      });
      return;
    }

    if (error.status === 400) {
      const errors = (error.error as { errors?: Record<string, string[]> } | null)?.errors;
      let hasFieldErrors = false;
      for (const field of ['premium', 'limit', 'deductible', 'expiringPremium'] as const) {
        const message = errors?.[field]?.[0];
        if (!message) continue;

        const control = this.form.controls[field];
        control.setErrors({ server: message });
        control.markAsTouched();
        hasFieldErrors = true;
      }
      this.state.set({
        kind: 'error',
        message: hasFieldErrors ? 'Provjeri označena polja.' : 'API je odbio podatke za Quote.',
      });
      return;
    }

    this.state.set({
      kind: 'error',
      message: error.status === 404
        ? 'Submission nije pronađen. Osvježi stranicu.'
        : 'Snimanje Quotea nije potvrđeno. Provjeri vezu s API-jem.',
    });
  }
}
