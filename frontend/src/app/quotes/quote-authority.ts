import { Feedback } from '../ui';
import { EnglishMessage } from '../english-message';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { SubmissionControlCheck } from '../submissions/submission-controls';
import { SubmissionService } from '../submissions/submission.service';
import { AuthorityReferral, QuoteOptionKey, QuoteService } from './quote.service';

type AuthorityState =
  | { kind: 'loading' }
  | { kind: 'error' }
  | { kind: 'ready'; check: SubmissionControlCheck; referral: AuthorityReferral | null };

@Component({
  selector: 'app-quote-authority',
  imports: [Feedback, EnglishMessage, CurrencyPipe, RouterLink],
  templateUrl: './quote-authority.html',
})
export class QuoteAuthority implements OnInit {
  private readonly submissions = inject(SubmissionService);
  private readonly quotes = inject(QuoteService);
  private readonly destroyRef = inject(DestroyRef);

  readonly submissionId = input.required<number>();
  readonly quoteId = input.required<number>();
  readonly optionId = input.required<number>();
  readonly optionLimit = input.required<number>();
  readonly statusRefreshed = output<void>();

  private readonly authorityState = signal<AuthorityState>({ kind: 'loading' });
  readonly state = this.authorityState.asReadonly();
  protected readonly referring = signal(false);
  protected readonly actionError = signal<string | null>(null);

  protected readonly canRefer = computed(() => {
    const current = this.state();
    if (current.kind !== 'ready' || current.check.status !== 'Amber') return false;

    const referral = current.referral;
    return referral === null ||
      (referral.approvedAt !== null && (referral.approvedLimit ?? 0) < this.optionLimit());
  });

  private readonly optionKey = computed<QuoteOptionKey>(() => ({
    submissionId: this.submissionId(), quoteId: this.quoteId(), optionId: this.optionId(),
  }));

  ngOnInit(): void {
    this.reload();
  }

  protected refresh(): void {
    this.reload();
    this.statusRefreshed.emit();
  }

  private reload(): void {
    this.authorityState.set({ kind: 'loading' });
    this.actionError.set(null);

    const option = this.optionKey();
    forkJoin({
      controls: this.submissions.getControls(option.submissionId, 'Quote', option.quoteId, option.optionId),
      response: this.quotes.getAuthorityReferral(option),
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ({ controls, response }) => {
        const check = controls.checks.find(item => item.code === 'UNDERWRITING_AUTHORITY');
        if (!check) {
          this.authorityState.set({ kind: 'error' });
          return;
        }

        this.authorityState.set({ kind: 'ready', check, referral: response.referral });
      },
      error: () => this.authorityState.set({ kind: 'error' }),
    });
  }

  protected refer(): void {
    if (!this.canRefer() || this.referring()) return;
    this.referring.set(true);
    this.actionError.set(null);
    this.quotes.referOption(this.optionKey()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.referring.set(false);
        this.reload();
      },
      error: (error: HttpErrorResponse) => {
        this.referring.set(false);
        this.actionError.set(error.error?.message ??
          'Save unconfirmed. Refresh the check and try again.');
      },
    });
  }
}
