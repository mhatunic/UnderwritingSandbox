import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, expand, map, of, Subject, switchMap, tap, timer } from 'rxjs';
import { Quote, QuoteListItem, QuoteOption, QuoteOptionAmounts, QuoteService } from './quote.service';

type OptionChange =
  | { status: 'saving'; quoteId: number; token: number; option: QuoteOptionAmounts }
  | { status: 'updating'; quoteId: number; token: number; option: QuoteOption };

@Injectable()
export class QuoteStore {
  private readonly quoteService = inject(QuoteService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshRequested = new Subject<number>();
  private readonly pending = new Map<number, { quote: Quote; matchOverride: boolean }>();
  private readonly list = signal<QuoteListItem[] | null>(null);
  private readonly selectedQuote = signal<{ quote: Quote; created: boolean } | null>(null);
  private readonly listUnavailable = signal(false);
  private readonly pendingQuotes = signal(0);
  private readonly optionChanges = signal<OptionChange[]>([]);
  private readonly optionErrors = signal(new Map<number, string>());
  private readonly chosenOptionId = signal<number | null>(null);
  private nextOptionToken = 0;

  readonly quotes = this.list.asReadonly();
  readonly selected = this.selectedQuote.asReadonly();
  readonly unavailable = this.listUnavailable.asReadonly();
  readonly pendingCount = computed(() =>
    this.pendingQuotes() + this.optionChanges().filter(change => change.status === 'updating').length);
  readonly optionError = computed(() => {
    const quote = this.selectedQuote()?.quote;
    return quote ? this.optionErrors().get(quote.id) : undefined;
  });
  readonly optionRows = computed(() => {
    const quote = this.selectedQuote()?.quote;
    if (!quote) return [];

    const projected = this.list()?.find(item => item.id === quote.id);
    const changes = this.optionChanges().filter(change => change.quoteId === quote.id);
    const saved = new Map<number, QuoteOption>();
    for (const option of quote.options) saved.set(option.id, option);
    for (const option of projected?.options ?? []) saved.set(option.id, option);
    for (const change of changes) {
      if (change.status === 'updating') saved.set(change.option.id, change.option);
    }

    const updatingIds = new Set(changes.flatMap(change => change.status === 'updating' ? [change.option.id] : []));
    const rows = [...saved.values()].sort((a, b) => a.id - b.id).map(option => ({
      key: `saved-${option.id}`,
      option,
      status: updatingIds.has(option.id) ? 'updating' as const : 'saved' as const,
    }));
    return [
      ...rows,
      ...changes.flatMap(change => change.status === 'saving' ? [{
        key: `saving-${change.token}`,
        option: change.option,
        status: 'saving' as const,
      }] : []),
    ];
  });
  readonly activeOption = computed(() => {
    const saved = this.optionRows().flatMap(row => row.status === 'saving' ? [] : [row.option]);
    return saved.find(option => option.id === this.chosenOptionId()) ?? saved[0];
  });

  constructor() {
    this.refreshRequested.pipe(
      switchMap(submissionId => this.read(submissionId).pipe(
        expand((available, attempt) => this.pendingCount() > 0 && attempt < 11
          ? timer(available ? 800 : 2000).pipe(switchMap(() => this.read(submissionId)))
          : EMPTY),
      )),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe();
  }

  refresh(submissionId: number): void {
    this.refreshRequested.next(submissionId);
  }

  close(): void {
    this.selectedQuote.set(null);
    this.chosenOptionId.set(null);
  }

  open(quote: Quote): void {
    if (this.selectedQuote()?.quote.id !== quote.id) this.chosenOptionId.set(null);
    this.selectedQuote.set({ quote: this.pending.get(quote.id)?.quote ?? quote, created: false });
  }

  recordSaved(quote: Quote, change: 'create' | 'override'): void {
    const current = this.selectedQuote();
    if (current?.quote.id !== quote.id) this.chosenOptionId.set(null);
    this.selectedQuote.set({
      quote,
      created: change === 'create' || (current?.quote.id === quote.id && current.created),
    });
    this.pending.set(quote.id, { quote, matchOverride: change === 'override' });
    this.pendingQuotes.set(this.pending.size);
    this.refresh(quote.submissionId);
  }

  chooseOption(optionId: number): void {
    this.chosenOptionId.set(optionId);
  }

  addOption(quote: Quote, option: QuoteOptionAmounts): void {
    const token = ++this.nextOptionToken;
    const errors = new Map(this.optionErrors());
    errors.delete(quote.id);
    this.optionErrors.set(errors);
    this.optionChanges.update(changes => [...changes, { status: 'saving', quoteId: quote.id, token, option }]);

    this.quoteService.addOption(quote.submissionId, quote.id, option)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: saved => {
          this.optionChanges.update(changes => changes.map(change => change.token === token
            ? { status: 'updating', quoteId: quote.id, token, option: saved }
            : change));
          this.refresh(quote.submissionId);
        },
        error: (error: HttpErrorResponse) => {
          this.optionChanges.update(changes => changes.filter(change => change.token !== token));
          const validationErrors = Object.values(error.error?.errors ?? {}).flat().filter(
            (message): message is string => typeof message === 'string',
          );
          const message = validationErrors.join(' ') || (typeof error.error?.message === 'string'
            ? error.error.message
            : 'Spremanje opcije nije potvrđeno. Osvježi listu prije ponovnog pokušaja.');
          this.optionErrors.update(current => new Map(current).set(quote.id, message));
          if (error.status === 0 || error.status >= 500) this.refresh(quote.submissionId);
        },
      });
  }

  private read(submissionId: number) {
    return this.quoteService.listForSubmission(submissionId).pipe(
      tap(quotes => {
        this.list.set(quotes);
        this.listUnavailable.set(false);

        for (const [id, expected] of this.pending) {
          const projected = quotes.find(quote => quote.id === id);
          if (projected && (!expected.matchOverride ||
            (projected.rateChangeOverridePercent === expected.quote.rateChangeOverridePercent &&
              projected.rateChangeOverrideComment === expected.quote.rateChangeOverrideComment))) {
            this.pending.delete(id);
          }
        }
        this.pendingQuotes.set(this.pending.size);
        this.optionChanges.update(changes => changes.filter(change =>
          change.status === 'saving' || !quotes.some(quote => quote.id === change.quoteId &&
            quote.options.some(option => option.id === change.option.id))));
      }),
      map(() => true),
      catchError(() => {
        this.listUnavailable.set(true);
        return of(false);
      }),
    );
  }
}
