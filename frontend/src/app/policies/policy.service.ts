import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface IssuedPolicy {
  policyId: number;
  insuredName: string;
  brokerName: string;
  issuedAt: string;
  boundLimit: number;
  submissionId: number;
  quoteId: number;
  quoteOptionId: number;
}

@Injectable({ providedIn: 'root' })
export class PolicyService {
  private readonly http = inject(HttpClient);

  getIssued(): Observable<IssuedPolicy[]> {
    return this.http.get<IssuedPolicy[]>('/api/policies');
  }
}
