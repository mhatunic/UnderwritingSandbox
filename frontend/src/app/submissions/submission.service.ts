import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { PageResult } from '../pagination/page-result';
import { CreateSubmissionRequest } from './create-submission-request';
import { SanctionsHit, SanctionsReviewState } from './sanctions-hit';
import { Submission, SubmissionListItem, UpdateRiskLocationsRequest } from './submission';
import { SubmissionAuditEntry } from './submission-audit-entry';
import { ControlStage, SubmissionControls } from './submission-controls';

@Injectable({ providedIn: 'root' })
export class SubmissionService {
  private readonly http = inject(HttpClient);

  getPage(page: number): Observable<PageResult<SubmissionListItem>> {
    return this.http.get<PageResult<SubmissionListItem>>('/submissions', { params: { page } });
  }

  getById(id: number): Observable<Submission> {
    return this.http.get<Submission>(`/api/submissions/${id}`);
  }

  getAuditTrail(id: number): Observable<SubmissionAuditEntry[]> {
    return this.http.get<SubmissionAuditEntry[]>(`/api/submissions/${id}/audit`);
  }

  getControls(id: number, stage: ControlStage = 'Quote', quoteId?: number, quoteOptionId?: number):
    Observable<SubmissionControls> {
    const params: Record<string, string | number> = { stage };
    if (quoteId !== undefined) params['quoteId'] = quoteId;
    if (quoteOptionId !== undefined) params['quoteOptionId'] = quoteOptionId;

    return this.http.get<SubmissionControls>(`/api/submissions/${id}/controls`, {
      params,
    });
  }

  create(request: CreateSubmissionRequest): Observable<Submission> {
    return this.http.post<Submission>('/submissions', request);
  }

  getSanctionsReview(id: number): Observable<SanctionsReviewState> {
    return this.http.get<SanctionsReviewState>(`/api/submissions/${id}/sanctions/review`);
  }

  attestSanctions(id: number, snapshot: string): Observable<void> {
    return this.http.post<void>(`/api/submissions/${id}/sanctions/attestation`, { snapshot });
  }

  resolveSanctionsHit(id: number, hit: SanctionsHit, reason: string): Observable<void> {
    const { partyKind, partyId, entryId } = hit;
    return this.http.post<void>(`/api/submissions/${id}/sanctions/false-positives`, {
      partyKind, partyId, entryId, reason,
    });
  }

  updateRiskLocations(id: number, request: UpdateRiskLocationsRequest): Observable<void> {
    return this.http.put<void>(`/api/submissions/${id}/risk-locations`, request);
  }
}
