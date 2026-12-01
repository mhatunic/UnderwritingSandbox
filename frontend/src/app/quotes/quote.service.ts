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
  isRenewal: boolean;
  expiringPremium: number | null;
  rateChangePercent: number | null;
  options: QuoteOption[];
}

@Injectable({ providedIn: 'root' })
export class QuoteService {
  private readonly http = inject(HttpClient);

  create(submissionId: number, request: CreateQuoteRequest): Observable<Quote> {
    return this.http.post<Quote>(`/api/submissions/${submissionId}/quotes`, request);
  }
}
