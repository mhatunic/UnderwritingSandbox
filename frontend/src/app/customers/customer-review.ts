import { DataTable, Feedback, PageHeader } from '../ui';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';

import { CustomerReviewEntry, CustomerReviewQueue, CustomerReviewService } from './customer-review.service';

type CustomerReviewState =
  | { kind: 'loading' }
  | { kind: 'success'; queue: CustomerReviewQueue }
  | { kind: 'error' };

@Component({
  imports: [DataTable, Feedback, PageHeader],
  selector: 'app-customer-review',
  templateUrl: './customer-review.html',
})
export class CustomerReviewPage implements OnInit {
  private readonly service = inject(CustomerReviewService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly state = signal<CustomerReviewState>({ kind: 'loading' });
  protected readonly verifyingId = signal<number | null>(null);
  protected readonly verificationMessage = signal<{ kind: 'success' | 'error'; text: string } | null>(null);

  ngOnInit(): void {
    this.service.getQueue().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (queue) => this.state.set({ kind: 'success', queue }),
      error: () => this.state.set({ kind: 'error' }),
    });
  }

  protected verifyCustomer(customer: CustomerReviewEntry): void {
    if (this.verifyingId() !== null) return;

    this.verifyingId.set(customer.id);
    this.verificationMessage.set(null);

    this.service.verifyCustomer(customer.id).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.verifyingId.set(null)),
    ).subscribe({
      next: () => {
        this.state.update((state) => {
          if (state.kind !== 'success') return state;

          return {
            kind: 'success',
            queue: {
              pending: state.queue.pending.filter((entry) => entry.id !== customer.id),
              nameConflicts: state.queue.nameConflicts.map((group) => ({
                ...group,
                customers: group.customers.map((entry) =>
                  entry.id === customer.id ? { ...entry, verificationStatus: 'Verified' } : entry,
                ),
              })),
            },
          };
        });
        this.verificationMessage.set({ kind: 'success', text: `Customer ${customer.name} (#${customer.id}) verified.` });
      },
      error: () => this.verificationMessage.set({
        kind: 'error',
        text: `Verification for customer #${customer.id} failed. Refresh the list or retry.`,
      }),
    });
  }
}
