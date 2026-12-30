import { Feedback, PageHeader } from '../ui';
import { EnglishMessage } from '../english-message';
import { Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, distinctUntilChanged, map, Observable, of, startWith, switchMap } from 'rxjs';
import { BrokerService } from '../brokers/broker.service';
import { BrokerCheckResponse } from '../brokers/broker-check-response';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import {
  FormBuilder,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';

import { SubmissionService } from './submission.service';
import { InsurerLegalEntity, LicensingService } from '../licensing/licensing.service';
import { notWhitespaceOnly, riskLocationFields } from './risk-location-form';

type BrokerCheckState =
  | { kind: 'idle' }
  | { kind: 'loading' }
  | { kind: 'success'; response: BrokerCheckResponse }
  | { kind: 'error' };


type CreateState =
  | { kind: 'idle' }
  | { kind: 'saving' }
  | { kind: 'success'; submissionId: number }
  | { kind: 'error'; message: string };

type RiskLocationField = `riskLocations[${number}].${'name' | 'countryCode'}`;
type AdditionalPartyField = `additionalParties[${number}].name`;
type SubmissionField = 'insuredName' | 'brokerId' | 'classOfBusiness' | 'limit' | 'inceptionDate'
  | 'proposedInsurerLegalEntityCode' | RiskLocationField | AdditionalPartyField;
type SubmissionFieldErrors = Partial<Record<SubmissionField, string>>;
type RiskLocationForm = FormGroup<ReturnType<typeof riskLocationFields>>;
type LegalEntityState =
  | { kind: 'loading' }
  | { kind: 'success'; entries: InsurerLegalEntity[] }
  | { kind: 'error' };

@Component({
  imports: [Feedback, EnglishMessage, PageHeader, ReactiveFormsModule, RouterLink],
  selector: 'app-create-submission',
  templateUrl: './create-submission.html',
})
export class CreateSubmissionPage implements OnInit {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly brokerService = inject(BrokerService);
  protected readonly brokerCheck = signal<BrokerCheckState>({ kind: 'idle' });
  private readonly http = inject(HttpClient);
  private readonly formBuilder = inject(FormBuilder);
  private readonly submissionService = inject(SubmissionService);
  private readonly licensingService = inject(LicensingService);
  protected readonly brokers = signal<{ id: number; name: string }[]>([]);
  protected readonly brokersLoading = signal(true);
  protected readonly brokersError = signal(false);
  protected readonly legalEntityState = signal<LegalEntityState>({ kind: 'loading' });
  protected readonly createState = signal<CreateState>({ kind: 'idle' });
  protected readonly serverFieldErrors = signal<SubmissionFieldErrors>({});
  protected readonly createForm = this.formBuilder.nonNullable.group({
    insuredName: ['', [Validators.required, notWhitespaceOnly]],
    brokerId: [0, [Validators.required, Validators.min(1)]],
    classOfBusiness: ['', [Validators.required, notWhitespaceOnly]],
    proposedInsurerLegalEntityCode: ['', Validators.required],
    limit: [0, [Validators.required, Validators.min(1)]],
    inceptionDate: ['', Validators.required],
    riskLocations: this.formBuilder.nonNullable.array<RiskLocationForm>([]),
    additionalParties: this.formBuilder.nonNullable.array<FormGroup<{ name: FormControl<string> }>>([]),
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

    this.http.get<{ id: number; name: string }[]>('/brokers')
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (brokers) => { this.brokers.set(brokers); this.brokersLoading.set(false); },
      error: () => { this.brokersError.set(true); this.brokersLoading.set(false); }
    });

    this.licensingService.getLegalEntities().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (entries) => this.legalEntityState.set({ kind: 'success', entries }),
      error: () => this.legalEntityState.set({ kind: 'error' }),
    });
  }

  protected submit(): void {
    if (this.createState().kind === 'saving' || this.createState().kind === 'success') return;

    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      return;
    }

    this.serverFieldErrors.set({});
    this.createState.set({ kind: 'saving' });

    this.submissionService.create(this.createForm.getRawValue())
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (submission) => {
        this.createState.set({ kind: 'success', submissionId: submission.id });
        void this.router.navigate(['/submissions', submission.id], {
          queryParams: { created: submission.id },
        });
      },
      error: (error: HttpErrorResponse) => {
        const fieldErrors = this.readServerFieldErrors(error);
        this.serverFieldErrors.set(fieldErrors);

        this.createState.set({
          kind: 'error',
          message:
            error.status === 409
              ? 'Multiple customers have this name. Review their records to continue.'
              : error.status === 400
              ? 'Submission rejected. Check the highlighted fields.'
              : 'Could not create submission. Check the API connection and try again.',
        });
      },
    });
  }

  protected addRiskLocation(): void {
    this.createForm.controls.riskLocations.push(this.formBuilder.nonNullable.group(
      riskLocationFields(this.formBuilder.nonNullable),
    ));
  }

  protected riskLocationField(index: number, field: 'name' | 'countryCode'): RiskLocationField {
    return `riskLocations[${index}].${field}`;
  }

  protected removeRiskLocation(index: number): void {
    this.createForm.controls.riskLocations.removeAt(index);
    this.serverFieldErrors.update((errors) => Object.fromEntries(
      Object.entries(errors).filter(([key]) => !key.startsWith('riskLocations[')),
    ));

    if (this.createState().kind === 'error') this.createState.set({ kind: 'idle' });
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

  protected addAdditionalParty(): void {
    this.createForm.controls.additionalParties.push(this.formBuilder.nonNullable.group({
      name: ['', [Validators.required, notWhitespaceOnly]],
    }));
  }

  protected additionalPartyField(index: number): AdditionalPartyField {
    return `additionalParties[${index}].name`;
  }

  protected removeAdditionalParty(index: number): void {
    this.createForm.controls.additionalParties.removeAt(index);
    this.serverFieldErrors.update((errors) => Object.fromEntries(
      Object.entries(errors).filter(([key]) => !key.startsWith('additionalParties[')),
    ));

    if (this.createState().kind === 'error') this.createState.set({ kind: 'idle' });
  }

  private readServerFieldErrors(error: HttpErrorResponse): SubmissionFieldErrors {
    const errors = (error.error as { errors?: Record<string, string[]> } | null)?.errors;
    if (!errors) {
      return {};
    }

    return Object.fromEntries(Object.entries(errors).map(([key, messages]) => [key, messages[0]]));
  }
}
