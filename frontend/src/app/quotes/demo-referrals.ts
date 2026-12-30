import { SarajevoDate } from '../sarajevo-date';
import { Feedback, PageHeader, DecisionPanel } from '../ui';
import { EnglishMessage } from '../english-message';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { DemoAuthorityReferralQueue, PendingAuthorityReferral, QuoteService } from './quote.service';

type QueueState =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; queue: DemoAuthorityReferralQueue };

@Component({
  selector: 'app-demo-referrals',
  imports: [SarajevoDate, Feedback, EnglishMessage, PageHeader, DecisionPanel, CurrencyPipe, ReactiveFormsModule, RouterLink],
  templateUrl: './demo-referrals.html',
})
export class DemoReferrals implements OnInit {
  private readonly quotes = inject(QuoteService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly state = signal<QueueState>({ kind: 'loading' });
  protected readonly selected = signal<PendingAuthorityReferral | null>(null);
  protected readonly saving = signal(false);
  protected readonly approvalError = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly approvalForm = new FormGroup({
    approvedLimit: new FormControl<number | null>(null, Validators.required),
  });

  ngOnInit(): void {
    this.reload();
  }

  protected reload(): void {
    this.closeReview();
    this.notice.set(null);
    this.state.set({ kind: 'loading' });
    this.quotes.getPendingAuthorityReferrals().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: queue => this.state.set({ kind: 'ready', queue }),
      error: (error: HttpErrorResponse) => this.state.set({
        kind: 'error', message: error.error?.message ?? 'Unable to load pending referrals.',
      }),
    });
  }

  protected review(referral: PendingAuthorityReferral): void {
    this.approvalError.set(null);
    this.notice.set(null);
    this.selected.set(referral);
    this.approvalForm.reset({ approvedLimit: this.minimumLimit(referral) });
  }

  protected closeReview(): void {
    this.selected.set(null);
    this.approvalError.set(null);
  }

  protected minimumLimit(referral: PendingAuthorityReferral): number {
    return Math.max(referral.requestedLimit, referral.currentLimit);
  }

  protected approve(referral: PendingAuthorityReferral): void {
    if (this.saving()) return;
    const limit = this.approvalForm.controls.approvedLimit.value;
    if (this.approvalForm.invalid || limit === null || limit < this.minimumLimit(referral)) {
      this.approvalForm.markAllAsTouched();
      return;
    }

    this.approvalError.set(null);
    this.saving.set(true);
    const { submissionId, quoteId, quoteOptionId: optionId, id } = referral;
    this.quotes.approveReferral({ submissionId, quoteId, optionId }, id, limit)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.state.update(view => view.kind === 'ready'
            ? { kind: 'ready', queue: { ...view.queue, referrals: view.queue.referrals.filter(item => item.id !== id) } }
            : view);
          this.saving.set(false);
          this.closeReview();
          this.notice.set(`Referral #${id} was approved.`);
        },
        error: (error: HttpErrorResponse) => {
          const details = error.error as { errors?: Record<string, string[]>; message?: string } | null;
          this.saving.set(false);
          this.approvalError.set(details?.errors?.['approvedLimit']?.[0] ?? details?.message ??
            'Approval unconfirmed. Refresh the list to check the status.');
        },
      });
  }
}
