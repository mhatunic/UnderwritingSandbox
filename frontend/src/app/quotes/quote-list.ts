import { DataTable, Feedback } from '../ui';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { Component, inject, input, OnInit, output } from '@angular/core';
import { Quote } from './quote.service';
import { QuoteStore } from './quote.store';

@Component({
  selector: 'app-quote-list',
  imports: [DataTable, Feedback, CurrencyPipe, DecimalPipe],
  templateUrl: './quote-list.html',
})
export class QuoteList implements OnInit {
  private readonly store = inject(QuoteStore);

  readonly selectedId = input<number>();
  readonly submissionId = input.required<number>();
  readonly opened = output<Quote>();
  protected readonly quotes = this.store.quotes;
  protected readonly unavailable = this.store.unavailable;
  protected readonly pendingCount = this.store.pendingCount;

  ngOnInit(): void {
    this.refresh();
  }

  protected refresh(): void {
    this.store.refresh(this.submissionId());
  }
}
