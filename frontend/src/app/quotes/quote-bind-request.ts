import { Component, computed, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, expand, finalize, of, Subject, switchMap, tap, timeout, timer } from 'rxjs';

import { BindRequest, BindRequestService, BindStatus } from './bind-request.service';

@Component({
  selector: 'app-quote-bind-request',
  templateUrl: './quote-bind-request.html',
  styleUrls: ['../app.css', './quote-bind-request.css'],
})
export class QuoteBindRequest implements OnInit {
  private readonly service = inject(BindRequestService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly trackRequest = new Subject<BindRequest>();

  readonly submissionId = input.required<number>();
  readonly quoteId = input.required<number>();
  readonly optionId = input.required<number>();
  readonly blockedReason = input.required<string | null>();
  readonly requestChanged = output<BindRequest | null>();

  protected readonly request = signal<BindRequest | null>(null);
  protected readonly loading = signal(true);
  protected readonly submitting = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly canRequest = computed(() => {
    const request = this.request();
    return !this.blockedReason() && !this.loading() && !this.loadFailed() && !this.submitting()
      && (request === null || request.status === 'Rejected');
  });
  protected readonly labels: Record<BindStatus, string> = {
    Requested: 'Zahtjev zaprimljen',
    Checking: 'Bind kontrole u toku',
    Bound: 'Bind uspješan',
    Rejected: 'Bind odbijen',
  };

  ngOnInit(): void {
    this.trackRequest.pipe(
      switchMap(initial => of(initial).pipe(
        expand(current => current.status === 'Requested' || current.status === 'Checking'
          ? timer(1000).pipe(switchMap(() => this.service.get(current.requestId).pipe(
            timeout(8000),
            tap(() => this.error.set(null)),
            catchError(() => {
              this.error.set('Status trenutno nije dostupan. Ponovo provjeravam isti zahtjev.');
              return of(current);
            }),
          )))
          : EMPTY),
      )),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(request => {
      this.request.set(request);
      this.requestChanged.emit(request);
    });

    this.loadLatest();
  }

  protected reload(): void {
    this.error.set(null);
    this.loadLatest();
  }

  protected submit(): void {
    if (!this.canRequest()) return;

    this.submitting.set(true);
    this.error.set(null);
    this.service.requestBind(this.optionKey()).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.submitting.set(false)),
    ).subscribe({
      next: request => this.trackRequest.next(request),
      error: () => {
        this.error.set('Slanje nije potvrđeno. Provjeravam postoji li zahtjev za ovu opciju.');
        this.loadLatest();
      },
    });
  }

  private loadLatest(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.service.latest(this.optionKey()).pipe(
      timeout(8000),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loading.set(false)),
    ).subscribe({
      next: ({ request }) => {
        if (request) this.trackRequest.next(request);
        else {
          this.request.set(null);
          this.requestChanged.emit(null);
        }
        if (this.error()) this.error.set(request
          ? null
          : 'Nema evidentiranog zahtjeva za ovu opciju. Možeš pokušati ponovo.');
      },
      error: () => {
        this.loadFailed.set(true);
        this.error.set('Status Bind zahtjeva trenutno nije dostupan.');
      },
    });
  }

  private optionKey() {
    return { submissionId: this.submissionId(), quoteId: this.quoteId(), optionId: this.optionId() };
  }
}
