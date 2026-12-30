import { Feedback } from '../ui';
import { EnglishMessage } from '../english-message';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';

import { riskLocationFields } from './risk-location-form';
import { RiskLocation, Submission } from './submission';
import { SubmissionService } from './submission.service';

type EditRow = FormGroup<ReturnType<typeof riskLocationFields> & { id: FormControl<number | null> }>;
type SaveState =
  | { kind: 'idle' | 'saving' | 'conflict' }
  | { kind: 'error'; message: string };

@Component({
  selector: 'app-risk-location-editor',
  imports: [Feedback, EnglishMessage, ReactiveFormsModule],
  templateUrl: './risk-location-editor.html',
})
export class RiskLocationEditor implements OnInit {
  readonly submission = input.required<Submission>();
  readonly saved = output<void>();
  readonly reloadRequested = output<void>();
  readonly cancelled = output<void>();

  private readonly formBuilder = inject(FormBuilder);
  private readonly service = inject(SubmissionService);
  private readonly destroyRef = inject(DestroyRef);
  private loadedVersion = 0;

  protected readonly saveState = signal<SaveState>({ kind: 'idle' });
  protected readonly form = this.formBuilder.group({ riskLocations: this.formBuilder.array<EditRow>([]) });

  ngOnInit(): void {
    const submission = this.submission();
    this.loadedVersion = submission.version;
    for (const location of submission.riskLocations) this.addLocation(location);
  }

  protected addLocation(location?: RiskLocation): void {
    this.form.controls.riskLocations.push(this.formBuilder.group({
      ...riskLocationFields(this.formBuilder.nonNullable, location),
      id: this.formBuilder.control<number | null>(location?.id ?? null),
    }));
  }

  protected removeLocation(index: number): void {
    this.form.controls.riskLocations.removeAt(index);
  }

  protected submit(): void {
    const current = this.saveState().kind;
    if (current === 'saving' || current === 'conflict') return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saveState.set({ kind: 'saving' });
    this.service.updateRiskLocations(this.submission().id, {
      version: this.loadedVersion,
      riskLocations: this.form.getRawValue().riskLocations,
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.saved.emit(),
      error: (error: HttpErrorResponse) => {
        if (error.status === 409) {
          this.saveState.set({ kind: 'conflict' });
          return;
        }

        this.saveState.set({
          kind: 'error',
          message: error.status === 400
            ? 'Check location names and country codes.'
            : 'Could not save locations. Try again.',
        });
      },
    });
  }
}
