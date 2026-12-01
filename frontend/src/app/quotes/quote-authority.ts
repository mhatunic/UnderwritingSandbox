import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin, Observable } from 'rxjs';
import { SubmissionControlCheck } from '../submissions/submission-controls';
import { SubmissionService } from '../submissions/submission.service';
import { AuthorityReferral, AuthorityReferralResponse, QuoteOptionKey, QuoteService } from './quote.service';

type AuthorityState =
  | { kind: 'loading' }
  | { kind: 'error' }
  | { kind: 'ready'; check: SubmissionControlCheck; referral: AuthorityReferral | null };
type AuthorityAction = 'referring' | 'approving';

@Component({
  selector: 'app-quote-authority',
  imports: [DecimalPipe, ReactiveFormsModule],
  templateUrl: './quote-authority.html',
  styleUrls: ['../app.css', './quote-authority.css'],
})
export class QuoteAuthority implements OnInit {
  private readonly submissions = inject(SubmissionService);
  private readonly quotes = inject(QuoteService);
  private readonly destroyRef = inject(DestroyRef);

  readonly submissionId = input.required<number>();
  readonly quoteId = input.required<number>();
  readonly optionId = input.required<number>();
  readonly optionLimit = input.required<number>();
  readonly approvalSaved = output<void>();

  protected readonly state = signal<AuthorityState>({ kind: 'loading' });
  protected readonly action = signal<AuthorityAction | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly approvedLimit = new FormControl<number | null>(null, Validators.required);
  protected readonly approvalForm = new FormGroup({ approvedLimit: this.approvedLimit });
  protected readonly minimumApprovedLimit = computed(() => {
    const current = this.state();
    const requestedLimit = current.kind === 'ready' ? current.referral?.requestedLimit : undefined;
    return Math.max(this.optionLimit(), requestedLimit ?? 0);
  });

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

  protected reload(): void {
    this.state.set({ kind: 'loading' });
    this.actionError.set(null);

    const option = this.optionKey();
    forkJoin({
      controls: this.submissions.getControls(option.submissionId, 'Quote', option.quoteId, option.optionId),
      response: this.quotes.getAuthorityReferral(option),
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ({ controls, response }) => {
        const check = controls.checks.find(item => item.code === 'UNDERWRITING_AUTHORITY');
        if (!check) {
          this.state.set({ kind: 'error' });
          return;
        }

        this.state.set({ kind: 'ready', check, referral: response.referral });
        this.approvedLimit.reset(this.minimumApprovedLimit());
      },
      error: () => this.state.set({ kind: 'error' }),
    });
  }

  protected refer(): void {
    if (!this.canRefer() || this.action() !== null) return;
    this.save('referring', this.quotes.referOption(this.optionKey()));
  }

  protected approve(referral: AuthorityReferral): void {
    if (referral.approvedAt !== null || this.action() !== null) return;

    const limit = this.approvedLimit.value;
    if (this.approvedLimit.invalid || limit === null || limit < this.minimumApprovedLimit()) {
      this.approvedLimit.markAsTouched();
      return;
    }

    this.save('approving', this.quotes.approveReferral(this.optionKey(), referral.id, limit));
  }

  private save(action: AuthorityAction, request: Observable<AuthorityReferralResponse>): void {
    this.action.set(action);
    this.actionError.set(null);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.action.set(null);
        this.reload();
        if (action === 'approving') this.approvalSaved.emit();
      },
      error: (error: HttpErrorResponse) => {
        const details = error.error as { errors?: Record<string, string[]>; message?: string } | null;
        this.action.set(null);
        this.actionError.set(details?.errors?.['approvedLimit']?.[0] ?? details?.message ??
          'Snimanje nije potvrđeno. Osvježi provjeru i pokušaj ponovo.');
      },
    });
  }
}
