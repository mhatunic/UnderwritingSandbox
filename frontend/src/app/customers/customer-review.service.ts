import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface CustomerReviewEntry {
  id: number;
  name: string;
  verificationStatus: string | null;
}

export interface CustomerReviewQueue {
  pending: CustomerReviewEntry[];
  nameConflicts: { normalizedName: string; customers: CustomerReviewEntry[] }[];
}

@Injectable({ providedIn: 'root' })
export class CustomerReviewService {
  private readonly http = inject(HttpClient);

  getQueue(): Observable<CustomerReviewQueue> {
    return this.http.get<CustomerReviewQueue>('/api/customers/review');
  }

  verifyCustomer(insuredId: number): Observable<void> {
    return this.http.post<void>(`/api/customers/${insuredId}/verify`, null);
  }
}
