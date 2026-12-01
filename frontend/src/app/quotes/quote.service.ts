import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface CreateQuoteRequest {
  premium: number | null;
  limit: number | null;
  deductible: number | null;
  isRenewal: boolean;
  expiringPremium: number | null;
}

export interface QuoteOption {
  id: number;
  premium: number;
  limit: number;
  deductible: number;
}

export interface Quote {
  id: number;
  submissionId: number;
  technicalPrice: number | null;
  benchmarkPrice: number | null;
  isRenewal: boolean | null;
  expiringPremium: number | null;
  rateChangePercent: number | null;
  rateChangeOverridePercent: number | null;
  rateChangeOverrideComment: string | null;
  effectiveRateChangePercent: number | null;
  options: QuoteOption[];
}

export interface OverrideRateChangeRequest {
  overridePercent: number | null;
  comment: string;
}

@Injectable({ providedIn: 'root' })
export class QuoteService {
  private readonly http = inject(HttpClient);

  create(submissionId: number, request: CreateQuoteRequest): Observable<Quote> {
    return this.http.post<Quote>(`/api/submissions/${submissionId}/quotes`, request);
  }

  overrideRateChange(submissionId: number, quoteId: number, request: OverrideRateChangeRequest): Observable<Quote> {
    return this.http.put<Quote>(
      `/api/submissions/${submissionId}/quotes/${quoteId}/rate-change-override`, request,
    );
  }
}
