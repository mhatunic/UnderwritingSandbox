import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface PolicyTaskReference {
  id: number;
  type: 'UploadDocumentation' | 'UnderwritingRationale';
  dueAt: string;
}

export const policyTaskLabels: Record<PolicyTaskReference['type'], string> = {
  UploadDocumentation: 'Učitaj dokumentaciju',
  UnderwritingRationale: 'Unesi obrazloženje odluke',
};

export interface IssuedPolicyTask extends PolicyTaskReference {
  status: 'Open' | 'Completed';
}

export interface PolicyFileTask extends IssuedPolicyTask {
  completedAt: string | null;
  rationale: string | null;
  documentFileName: string | null;
}

export interface PolicyFileDetails {
  policyId: number;
  issuedAt: string;
  fileClosedAt: string | null;
  submissionId: number;
  quoteId: number;
  quoteOptionId: number;
  postBindTasks: PolicyFileTask[];
}

export interface ClosedPolicyFile {
  fileClosedAt: string;
}

export interface IssuedPolicy {
  policyId: number;
  insuredName: string;
  brokerName: string;
  issuedAt: string;
  boundLimit: number;
  submissionId: number;
  quoteId: number;
  quoteOptionId: number;
  fileClosedAt: string | null;
  postBindTasks: IssuedPolicyTask[];
}

@Injectable({ providedIn: 'root' })
export class PolicyService {
  private readonly http = inject(HttpClient);

  getIssued(): Observable<IssuedPolicy[]> {
    return this.http.get<IssuedPolicy[]>('/api/policies');
  }

  getFile(policyId: number): Observable<PolicyFileDetails> {
    return this.http.get<PolicyFileDetails>(`/api/policies/${policyId}/file`);
  }

  completeRationale(policyId: number, taskId: number, rationale: string): Observable<void> {
    return this.http.put<void>(`/api/policies/${policyId}/post-bind-tasks/${taskId}/rationale`, { rationale });
  }

  uploadDocument(policyId: number, taskId: number, file: File): Observable<void> {
    const form = new FormData();
    form.append('file', file);
    return this.http.put<void>(`/api/policies/${policyId}/post-bind-tasks/${taskId}/document`, form);
  }

  closeFile(policyId: number): Observable<ClosedPolicyFile> {
    return this.http.post<ClosedPolicyFile>(`/api/policies/${policyId}/file/close`, null);
  }
}
