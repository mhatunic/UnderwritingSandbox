import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { QuoteOptionKey } from './quote.service';

export type BindStatus = 'Requested' | 'Checking' | 'Bound' | 'Rejected';

export interface BindRequest {
  requestId: number;
  quoteOptionId: number;
  status: BindStatus;
  requestedAt: string;
  completedAt: string | null;
  rejectionReasons: string[];
}

@Injectable({ providedIn: 'root' })
export class BindRequestService {
  private readonly http = inject(HttpClient);

  latest(option: QuoteOptionKey): Observable<{ request: BindRequest | null }> {
    return this.http.get<{ request: BindRequest | null }>(this.optionUrl(option));
  }

  requestBind(option: QuoteOptionKey): Observable<BindRequest> {
    return this.http.post<BindRequest>(this.optionUrl(option), {});
  }

  get(requestId: number): Observable<BindRequest> {
    return this.http.get<BindRequest>(`/api/bind-requests/${requestId}`);
  }

  private optionUrl({ submissionId, quoteId, optionId }: QuoteOptionKey): string {
    return `/api/submissions/${submissionId}/quotes/${quoteId}/options/${optionId}/bind`;
  }
}
