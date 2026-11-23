import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { CustomerReviewQueue, CustomerReviewService } from './customer-review.service';

type CustomerReviewState =
  | { kind: 'loading' }
  | { kind: 'success'; queue: CustomerReviewQueue }
  | { kind: 'error' };

@Component({
  selector: 'app-customer-review',
  templateUrl: './customer-review.html',
  styleUrl: '../app.css',
})
export class CustomerReviewPage implements OnInit {
  private readonly service = inject(CustomerReviewService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly state = signal<CustomerReviewState>({ kind: 'loading' });

  ngOnInit(): void {
    this.service.getQueue().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (queue) => this.state.set({ kind: 'success', queue }),
      error: () => this.state.set({ kind: 'error' }),
    });
  }
}
