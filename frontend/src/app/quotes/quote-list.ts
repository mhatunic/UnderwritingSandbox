import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, expand, map, of, startWith, Subject, switchMap, tap, timer } from 'rxjs';
import { Quote, QuoteListItem, QuoteService } from './quote.service';

@Component({
  selector: 'app-quote-list',
  imports: [DecimalPipe],
  templateUrl: './quote-list.html',
  styleUrl: '../app.css',
  styles: [`
    :host { display: block; margin-top: 20px; }
    .quote-list-title { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; }
    .quote-list-title h3 { margin: 0; }
    button { padding: 6px 10px; font-size: 0.85rem; }
    .table-container { margin-top: 10px; }
  `],
})
export class QuoteList implements OnInit {
  private readonly quoteService = inject(QuoteService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshRequested = new Subject<void>();
  private readonly pending = new Map<number, { quote: Quote; matchOverride: boolean }>();

  readonly submissionId = input.required<number>();
  readonly opened = output<Quote>();
  protected readonly quotes = signal<QuoteListItem[] | null>(null);
  protected readonly unavailable = signal(false);
  protected readonly pendingCount = signal(0);

  ngOnInit(): void {
    this.refreshRequested.pipe(
      startWith(undefined),
      switchMap(() => this.read().pipe(
        expand((available, attempt) => this.pending.size > 0 && attempt < 11
          ? timer(available ? 800 : 2000).pipe(switchMap(() => this.read()))
          : EMPTY),
      )),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe();
  }

  awaitProjection(quote: Quote, matchOverride = false): void {
    this.pending.set(quote.id, { quote, matchOverride });
    this.pendingCount.set(this.pending.size);
    this.refresh();
  }

  protected refresh(): void {
    this.refreshRequested.next();
  }

  private read() {
    return this.quoteService.listForSubmission(this.submissionId()).pipe(
      tap(quotes => {
        this.quotes.set(quotes);
        this.unavailable.set(false);

        for (const [id, expected] of this.pending) {
          const projected = quotes.find(quote => quote.id === id);
          if (projected && (!expected.matchOverride ||
            (projected.rateChangeOverridePercent === expected.quote.rateChangeOverridePercent &&
              projected.rateChangeOverrideComment === expected.quote.rateChangeOverrideComment))) {
            this.pending.delete(id);
          }
        }
        this.pendingCount.set(this.pending.size);
      }),
      map(() => true),
      catchError(() => {
        this.unavailable.set(true);
        return of(false);
      }),
    );
  }
}
