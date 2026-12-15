import { HttpErrorResponse } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { catchError, distinctUntilChanged, EMPTY, map, switchMap } from 'rxjs';

import { CreateQuoteRequest, OverrideRateChangeRequest, Quote, QuoteService } from './quote.service';
import { BindRequest } from './bind-request.service';
import { QuoteBindRequest } from './quote-bind-request';
import { QuoteBindCheck } from './quote-bind-check';
import { QuoteAuthority } from './quote-authority';
import { QuoteList } from './quote-list';
import { QuoteStore } from './quote.store';

type QuoteField = Exclude<keyof CreateQuoteRequest, 'isRenewal'>;
type SaveState =
  | { kind: 'idle' | 'saving' }
  | { kind: 'error'; message: string };
type OverrideState =
  | { kind: 'closed' | 'saving' }
  | { kind: 'editing'; error?: string };

@Component({
  selector: 'app-create-quote',
  imports: [ReactiveFormsModule, DecimalPipe, RouterLink, QuoteBindCheck, QuoteBindRequest, QuoteAuthority, QuoteList],
  providers: [QuoteStore],
  templateUrl: './create-quote.html',
  styleUrls: ['../app.css', './create-quote.css'],
})
export class CreateQuote implements OnInit {
  private readonly quoteService = inject(QuoteService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly store = inject(QuoteStore);

  readonly submissionId = input.required<number>();
  readonly blockedReason = input.required<string | null>();
  readonly phase = input.required<'quotes' | 'bind'>();
  readonly bindRequestChanged = output<BindRequest | null>();
  protected readonly state = signal<SaveState>({ kind: 'idle' });
  protected readonly restoreError = signal(false);
  protected readonly overrideState = signal<OverrideState>({ kind: 'closed' });
  protected readonly overrideCommentMaxLength = 500;
  protected readonly overrideForm = new FormGroup({
    overridePercent: new FormControl<number | null>(null, [Validators.required, Validators.min(-100)]),
    comment: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/\S/), Validators.maxLength(this.overrideCommentMaxLength)],
    }),
  });
  protected readonly optionFields = [
    { name: 'premium', label: 'Premium', min: 0 },
    { name: 'limit', label: 'Limit', min: 0.01 },
    { name: 'deductible', label: 'Deductible', min: 0 },
  ] as const;
  protected readonly optionForm = new FormGroup({
    premium: new FormControl<number | null>(null, [Validators.required, Validators.min(0)]),
    limit: new FormControl<number | null>(null, [Validators.required, Validators.min(0.01)]),
    deductible: new FormControl<number | null>(null, [Validators.required, Validators.min(0)]),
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

  ngOnInit(): void {
    this.route.queryParamMap.pipe(
      map(params => ({ quoteId: Number(params.get('quote')), optionId: Number(params.get('option')) })),
      distinctUntilChanged((previous, current) =>
        previous.quoteId === current.quoteId && previous.optionId === current.optionId),
      switchMap(({ quoteId, optionId }) => {
        this.restoreError.set(false);
        if (!Number.isSafeInteger(quoteId) || quoteId <= 0) {
          this.store.close();
          return EMPTY;
        }

        const selected = this.store.selected()?.quote;
        if (selected?.id === quoteId) {
          this.store.chooseOption(optionId);
          return EMPTY;
        }

        this.store.close();
        this.overrideState.set({ kind: 'closed' });
        this.optionForm.reset();
        return this.quoteService.get(this.submissionId(), quoteId).pipe(
          map(quote => ({ quote, optionId })),
          catchError(() => {
            this.restoreError.set(true);
            return EMPTY;
          }),
        );
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(({ quote, optionId }) => {
      if (this.store.selected() || this.state().kind === 'saving') return;
      this.store.open(quote);
      this.store.chooseOption(optionId);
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
          this.optionForm.reset();
          this.state.set({ kind: 'idle' });
          this.store.recordSaved(quote, 'create');
          this.rememberSelection(quote.id);
        },
        error: (error: HttpErrorResponse) => this.showSaveError(error),
      });
  }

  protected openQuote(quote: Quote): void {
    if (this.state().kind === 'saving' || this.overrideState().kind === 'saving') return;
    this.overrideState.set({ kind: 'closed' });
    this.state.set({ kind: 'idle' });
    if (this.store.selected()?.quote.id !== quote.id) this.optionForm.reset();
    this.store.open(quote);
    this.rememberSelection(quote.id);
  }

  protected chooseOption(quoteId: number, optionId: number): void {
    this.store.chooseOption(optionId);
    this.rememberSelection(quoteId);
  }

  private rememberSelection(quoteId: number): void {
    this.restoreError.set(false);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { quote: quoteId, option: this.store.activeOption()?.id ?? null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected addOption(quote: Quote): void {
    if (this.blockedReason()) return;
    if (this.optionForm.invalid) {
      this.optionForm.markAllAsTouched();
      return;
    }

    const { premium, limit, deductible } = this.optionForm.getRawValue();
    if (premium === null || limit === null || deductible === null) return;

    this.store.addOption(quote, { premium, limit, deductible });
    this.optionForm.reset();
  }

  protected optionFieldMessage(field: keyof typeof this.optionForm.controls): string | null {
    return this.amountFieldMessage(this.optionForm.controls[field]);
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
    const current = this.store.selected();
    if (this.blockedReason() || !current || this.overrideState().kind !== 'editing') return;
    if (this.overrideForm.invalid) {
      this.overrideForm.markAllAsTouched();
      return;
    }

    this.overrideState.set({ kind: 'saving' });
    this.quoteService.overrideRateChange(current.quote.submissionId, current.quote.id, this.overrideForm.getRawValue())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (quote) => {
          this.store.recordSaved(quote, 'override');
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
    return this.amountFieldMessage(this.form.controls[field]);
  }

  private amountFieldMessage(control: FormControl<number | null>): string | null {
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
