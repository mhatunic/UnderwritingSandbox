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

export type QuoteOptionAmounts = Omit<QuoteOption, 'id'>;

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

export interface QuoteListItem extends Quote {
  brokerId: number;
  brokerName: string;
  insuredName: string;
}

export interface OverrideRateChangeRequest {
  overridePercent: number | null;
  comment: string;
}

export interface AuthorityReferral {
  id: number;
  quoteOptionId: number;
  underwriterId: string;
  requestedLimit: number;
  approverId: string | null;
  approvedLimit: number | null;
  approvedAt: string | null;
}

export interface AuthorityReferralResponse {
  referral: AuthorityReferral | null;
}

export interface QuoteOptionKey {
  submissionId: number;
  quoteId: number;
  optionId: number;
}

export interface PendingAuthorityReferral {
  id: number;
  submissionId: number;
  quoteId: number;
  quoteOptionId: number;
  insuredName: string;
  underwriterId: string;
  requestedLimit: number;
  currentLimit: number;
  requestedAt: string;
}

export interface DemoAuthorityReferralQueue {
  approverId: string;
  referrals: PendingAuthorityReferral[];
}

@Injectable({ providedIn: 'root' })
export class QuoteService {
  private readonly http = inject(HttpClient);

  create(submissionId: number, request: CreateQuoteRequest): Observable<Quote> {
    return this.http.post<Quote>(`/api/submissions/${submissionId}/quotes`, request);
  }

  addOption(submissionId: number, quoteId: number, request: QuoteOptionAmounts): Observable<QuoteOption> {
    return this.http.post<QuoteOption>(`/api/submissions/${submissionId}/quotes/${quoteId}/options`, request);
  }

  get(submissionId: number, quoteId: number): Observable<Quote> {
    return this.http.get<Quote>(`/api/submissions/${submissionId}/quotes/${quoteId}`);
  }

  listForSubmission(submissionId: number): Observable<QuoteListItem[]> {
    return this.http.get<QuoteListItem[]>(`/api/submissions/${submissionId}/quotes`);
  }

  overrideRateChange(submissionId: number, quoteId: number, request: OverrideRateChangeRequest): Observable<Quote> {
    return this.http.put<Quote>(
      `/api/submissions/${submissionId}/quotes/${quoteId}/rate-change-override`, request,
    );
  }

  getAuthorityReferral(option: QuoteOptionKey): Observable<AuthorityReferralResponse> {
    return this.http.get<AuthorityReferralResponse>(this.referralsUrl(option));
  }

  getPendingAuthorityReferrals(): Observable<DemoAuthorityReferralQueue> {
    return this.http.get<DemoAuthorityReferralQueue>('/api/submissions/authority-referrals');
  }

  referOption(option: QuoteOptionKey): Observable<AuthorityReferralResponse> {
    return this.http.post<AuthorityReferralResponse>(this.referralsUrl(option), {});
  }

  approveReferral(option: QuoteOptionKey, referralId: number, approvedLimit: number):
    Observable<AuthorityReferralResponse> {
    return this.http.post<AuthorityReferralResponse>(
      `${this.referralsUrl(option)}/${referralId}/approval`, { approvedLimit },
    );
  }

  private referralsUrl({ submissionId, quoteId, optionId }: QuoteOptionKey): string {
    return `/api/submissions/${submissionId}/quotes/${quoteId}/options/${optionId}/referrals`;
  }
}
