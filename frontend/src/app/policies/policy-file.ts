import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, filter, finalize, map, Observable, of, startWith, Subject, switchMap, takeUntil } from 'rxjs';

import { PolicyFileDetails, PolicyService, policyTaskLabels, PolicyTaskReference } from './policy.service';

type FileState =
  | { kind: 'loading' | 'not-found' | 'error' }
  | { kind: 'ready'; file: PolicyFileDetails };

type FileAction = 'rationale' | 'document' | 'close';

interface ActionFeedback {
  action: FileAction;
  kind: 'success' | 'error';
  message: string;
  openTasks?: PolicyTaskReference[];
}

interface PolicyFileError {
  message?: string;
  detail?: string;
  errors?: Partial<Record<'rationale' | 'file', string[]>>;
  openTasks?: PolicyTaskReference[];
}

@Component({
  selector: 'app-policy-file',
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './policy-file.html',
  styleUrls: ['../app.css', './policy-file.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PolicyFilePage {
  private readonly route = inject(ActivatedRoute);
  private readonly service = inject(PolicyService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshRequested = new Subject<void>();
  private readonly policyId$ = this.route.paramMap.pipe(
    map(params => Number(params.get('policyId'))),
    distinctUntilChanged(),
  );

  protected readonly taskLabels = policyTaskLabels;
  protected readonly maxRationaleLength = 4_000;
  protected readonly rationale = new FormControl('', { nonNullable: true });
  private readonly document = signal<File | null>(null);
  protected readonly busy = signal<FileAction | null>(null);
  protected readonly feedback = signal<ActionFeedback | null>(null);

  protected readonly state = toSignal(this.policyId$.pipe(
    switchMap(policyId => {
      this.rationale.reset();
      this.document.set(null);
      this.feedback.set(null);

      if (!Number.isSafeInteger(policyId) || policyId < 1 || policyId > 2_147_483_647)
        return of<FileState>({ kind: 'not-found' });

      return this.refreshRequested.pipe(
        startWith(undefined),
        switchMap(() => this.service.getFile(policyId).pipe(
          map((file): FileState => ({ kind: 'ready', file })),
          catchError((error: HttpErrorResponse) =>
            of<FileState>({ kind: error.status === 404 ? 'not-found' : 'error' })),
        )),
        startWith<FileState>({ kind: 'loading' }),
      );
    }),
  ), { initialValue: { kind: 'loading' } as FileState });

  protected readonly openTasks = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready' || state.file.fileClosedAt) return [];

    const feedback = this.feedback();
    if (feedback?.action === 'close' && feedback.openTasks) return feedback.openTasks;

    return state.file.postBindTasks.filter(task => task.status === 'Open');
  });

  protected refresh(): void {
    this.refreshRequested.next();
  }

  protected saveRationale(policyId: number, taskId: number): void {
    const rationale = this.rationale.getRawValue().trim();
    if (!rationale || rationale.length > this.maxRationaleLength) {
      this.feedback.set({
        action: 'rationale', kind: 'error', message: 'Unesi obrazloženje od 1 do 4000 znakova.',
      });
      return;
    }

    this.runAction(policyId, 'rationale', this.service.completeRationale(policyId, taskId, rationale),
      'Obrazloženje je sačuvano.');
  }

  protected selectDocument(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.document.set(input.files?.item(0) ?? null);
    if (this.feedback()?.action === 'document') this.feedback.set(null);
  }

  protected uploadDocument(policyId: number, taskId: number): void {
    const file = this.document();
    if (!file || !file.name.toLowerCase().endsWith('.pdf') || file.size === 0 || file.size > 5 * 1024 * 1024) {
      this.feedback.set({
        action: 'document', kind: 'error', message: 'Odaberi PDF dokument veličine do 5 MiB.',
      });
      return;
    }

    this.runAction(policyId, 'document', this.service.uploadDocument(policyId, taskId, file),
      'Dokument je učitan.');
  }

  protected closeFile(policyId: number): void {
    this.runAction(policyId, 'close', this.service.closeFile(policyId), 'Dosje je zatvoren.');
  }

  private runAction(policyId: number, action: FileAction, request: Observable<unknown>, success: string): void {
    if (this.busy()) return;

    this.feedback.set(null);
    this.busy.set(action);
    request.pipe(
      takeUntil(this.policyId$.pipe(filter(current => current !== policyId))),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.busy.set(null)),
    ).subscribe({
      next: () => {
        if (action === 'rationale') this.rationale.reset();
        if (action === 'document') this.document.set(null);
        this.feedback.set({ action, kind: 'success', message: success });
        this.refresh();
      },
      error: (error: HttpErrorResponse) => this.showActionError(action, error),
    });
  }

  private showActionError(action: FileAction, error: HttpErrorResponse): void {
    const body = error.error as PolicyFileError | null;
    const fieldError = body?.errors?.rationale?.[0] ?? body?.errors?.file?.[0];
    const message = fieldError ?? body?.message ?? body?.detail ??
      (error.status === 413 ? 'PDF dokument može imati najviše 5 MiB.' : 'Akcija nije uspjela. Pokušaj ponovo.');

    this.feedback.set({
      action,
      kind: 'error',
      message,
      openTasks: action === 'close' && error.status === 409 ? body?.openTasks : undefined,
    });
  }
}
