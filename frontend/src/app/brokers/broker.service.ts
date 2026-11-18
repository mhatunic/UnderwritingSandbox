import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BrokerCheckResponse } from './broker-check-response';

@Injectable({ providedIn: 'root' })
export class BrokerService {
  private readonly http = inject(HttpClient);

  checkAtQuote(brokerId: number): Observable<BrokerCheckResponse> {
    return this.http.get<BrokerCheckResponse>(`/brokers/${brokerId}/check`, {
      params: { stage: 'Quote' },
    });
  }
}
