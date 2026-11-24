import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface InsurerLegalEntity {
  code: string;
  name: string;
}

@Injectable({ providedIn: 'root' })
export class LicensingService {
  private readonly http = inject(HttpClient);

  getLegalEntities(): Observable<InsurerLegalEntity[]> {
    return this.http.get<InsurerLegalEntity[]>('/api/licensing/legal-entities');
  }
}
