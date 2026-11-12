import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { Submission } from './submissions/submission';
import { SubmissionService } from './submissions/submission.service';

interface HealthResponse {
  status: string;
  service: string;
}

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
  | { kind: 'error' };

@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly formBuilder = inject(FormBuilder);
  private readonly submissionService = inject(SubmissionService);
  protected readonly title = 'Underwriting Controls Sandbox';
  protected readonly health = signal<HealthState>({ kind: 'loading' });
  protected readonly submissionState = signal<SubmissionState>({ kind: 'loading' });
  protected readonly createState = signal<CreateState>({ kind: 'idle' });
  protected readonly createForm = this.formBuilder.nonNullable.group({
    insuredName: ['', Validators.required],
    broker: ['', Validators.required],
    classOfBusiness: ['', Validators.required],
    limit: [0, [Validators.required, Validators.min(1)]],
    inceptionDate: ['', Validators.required],
  });

  ngOnInit(): void {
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
          broker: '',
          classOfBusiness: '',
          limit: 0,
          inceptionDate: '',
        });
      },
      error: () => {
        this.createState.set({ kind: 'error' });
      },
    });
  }
}
