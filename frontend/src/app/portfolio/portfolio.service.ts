import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface PortfolioLimitTotal {
  region: string;
  classOfBusiness: string;
  totalBoundLimit: number;
}

@Injectable({ providedIn: 'root' })
export class PortfolioService {
  private readonly http = inject(HttpClient);

  getLimits(): Observable<PortfolioLimitTotal[]> {
    return this.http.get<PortfolioLimitTotal[]>('/api/portfolio/limits');
  }
}
