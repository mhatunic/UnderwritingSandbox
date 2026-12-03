import { DecimalPipe } from '@angular/common';
import { Component, inject, input, OnInit, output } from '@angular/core';
import { Quote } from './quote.service';
import { QuoteStore } from './quote.store';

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
  private readonly store = inject(QuoteStore);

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
