import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, distinctUntilChanged, map, Observable, of, startWith, switchMap } from 'rxjs';
import { BrokerService } from './brokers/broker.service';
import { BrokerCheckResponse } from './brokers/broker-check-response';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';

import { Submission } from './submissions/submission';
import { SubmissionService } from './submissions/submission.service';

interface HealthResponse {
  status: string;
  service: string;
}

type BrokerCheckState =
  | { kind: 'idle' }
  | { kind: 'loading' }
  | { kind: 'success'; response: BrokerCheckResponse }
  | { kind: 'error' };

type HealthState =
  | { kind: 'loading' }
  | { kind: 'success'; response: HealthResponse }
  | { kind: 'error' };

type SubmissionState =
  | { kind: 'loading' }
  | { kind: 'success'; submissions: Submission[] }
  | { kind: 'error' };

type CreateState =
  | { kind: 'idle' }
  | { kind: 'saving' }
  | { kind: 'success'; submissionId: number }
  | { kind: 'error'; message: string };

type SubmissionField = 'insuredName' | 'brokerId' | 'classOfBusiness' | 'limit' | 'inceptionDate';
type SubmissionFieldErrors = Partial<Record<SubmissionField, string>>;

const notWhitespaceOnly: ValidatorFn = (
  control: AbstractControl,
): ValidationErrors | null => {
  const value = control.value;
  return typeof value === 'string' && value.length > 0 && value.trim().length === 0
    ? { whitespaceOnly: true }
    : null;
};

@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly brokerService = inject(BrokerService);
  protected readonly brokerCheck = signal<BrokerCheckState>({ kind: 'idle' });
  private readonly http = inject(HttpClient);
  private readonly formBuilder = inject(FormBuilder);
  private readonly submissionService = inject(SubmissionService);
  protected readonly brokers = signal<{ id: number; name: string }[]>([]);
  protected readonly brokersLoading = signal(true);
  protected readonly brokersError = signal(false);
  protected readonly title = 'Underwriting Controls Sandbox';
  protected readonly health = signal<HealthState>({ kind: 'loading' });
  protected readonly submissionState = signal<SubmissionState>({ kind: 'loading' });
  protected readonly createState = signal<CreateState>({ kind: 'idle' });
  protected readonly serverFieldErrors = signal<SubmissionFieldErrors>({});
  protected readonly createForm = this.formBuilder.nonNullable.group({
    insuredName: ['', [Validators.required, notWhitespaceOnly]],
    brokerId: [0, [Validators.required, Validators.min(1)]],
    classOfBusiness: ['', [Validators.required, notWhitespaceOnly]],
    limit: [0, [Validators.required, Validators.min(1)]],
    inceptionDate: ['', Validators.required],
  });

  ngOnInit(): void {
    this.createForm.controls.brokerId.valueChanges.pipe(
      distinctUntilChanged(),
      switchMap((brokerId): Observable<BrokerCheckState> => {
        if (brokerId <= 0) return of({ kind: 'idle' });

        return this.brokerService.checkAtQuote(brokerId).pipe(
          map((response): BrokerCheckState => ({ kind: 'success', response })),
          startWith<BrokerCheckState>({ kind: 'loading' }),
          catchError(() => of<BrokerCheckState>({ kind: 'error' })),
        );
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe((state) => this.brokerCheck.set(state));


    this.http.get<{ id: number; name: string }[]>('/brokers').subscribe({
      next: (brokers) => { this.brokers.set(brokers); this.brokersLoading.set(false); },
      error: () => { this.brokersError.set(true); this.brokersLoading.set(false); }
    });
    this.http.get<HealthResponse>('/health').subscribe({
      next: (response) => this.health.set({ kind: 'success', response }),
      error: () => this.health.set({ kind: 'error' }),
    });

    this.submissionService.getAll().subscribe({
      next: (submissions) => {
        this.submissionState.set({ kind: 'success', submissions });
      },
      error: () => {
        this.submissionState.set({ kind: 'error' });
      },
    });
  }

  protected submit(): void {
    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      return;
    }

    this.serverFieldErrors.set({});
    this.createState.set({ kind: 'saving' });

    this.submissionService.create(this.createForm.getRawValue()).subscribe({
      next: (submission) => {
        this.submissionState.update((currentState) => {
          if (currentState.kind !== 'success') {
            return currentState;
          }

          return {
            kind: 'success',
            submissions: [...currentState.submissions, submission],
          };
        });

        this.createState.set({ kind: 'success', submissionId: submission.id });
        this.createForm.reset({
          insuredName: '',
          brokerId: 0,
          classOfBusiness: '',
          limit: 0,
          inceptionDate: '',
        });
      },
      error: (error: HttpErrorResponse) => {
        const fieldErrors = this.readServerFieldErrors(error);
        this.serverFieldErrors.set(fieldErrors);

        this.createState.set({
          kind: 'error',
          message:
            error.status === 400
              ? 'Backend je odbio submission podatke. Provjeri označena polja.'
              : 'Submission nije moguće kreirati. Provjeri vezu s API-jem i pokušaj ponovo.',
        });
      },
    });
  }

  protected clearServerFieldError(field: SubmissionField): void {
    this.serverFieldErrors.update((currentErrors) => {
      const updatedErrors = { ...currentErrors };
      delete updatedErrors[field];
      return updatedErrors;
    });

    if (this.createState().kind === 'error') {
      this.createState.set({ kind: 'idle' });
    }
  }

  private readServerFieldErrors(error: HttpErrorResponse): SubmissionFieldErrors {
    const errors = (error.error as { errors?: Record<string, string[]> } | null)?.errors;
    if (!errors) {
      return {};
    }

    return {
      insuredName: errors['insuredName']?.[0],
      brokerId: errors['brokerId']?.[0],
      classOfBusiness: errors['classOfBusiness']?.[0],
      limit: errors['limit']?.[0],
      inceptionDate: errors['inceptionDate']?.[0],
    };
  }
}
