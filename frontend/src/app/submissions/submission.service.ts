import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { CreateSubmissionRequest } from './create-submission-request';
import { Submission } from './submission';

@Injectable({ providedIn: 'root' })
export class SubmissionService {
  private readonly http = inject(HttpClient);

  getAll(): Observable<Submission[]> {
    return this.http.get<Submission[]>('/submissions');
  }

  create(request: CreateSubmissionRequest): Observable<Submission> {
    return this.http.post<Submission>('/submissions', request);
  }
}
