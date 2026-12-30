import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { PageResult } from '../pagination/page-result';

export interface PolicyTaskReference {
  id: number;
  type: 'UploadDocumentation' | 'UnderwritingRationale';
  dueAt: string;
}

export const policyTaskLabels: Record<PolicyTaskReference['type'], string> = {
  UploadDocumentation: 'Upload documentation',
  UnderwritingRationale: 'Enter a decision rationale',
};

export interface IssuedPolicyTask extends PolicyTaskReference {
  status: 'Open' | 'Completed';
}

export interface PolicyTaskReminder {
  reminderDay: 14 | 21;
  createdAt: string;
}

export interface OverduePostBindTask extends Pick<PolicyTaskReference, 'type' | 'dueAt'> {
  taskId: number;
  policyId: number;
}

export interface PolicyFileTask extends IssuedPolicyTask {
  isOverdue: boolean;
  completedAt: string | null;
  rationale: string | null;
  documentFileName: string | null;
  reminders: PolicyTaskReminder[];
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

  getIssued(page: number): Observable<PageResult<IssuedPolicy>> {
    return this.http.get<PageResult<IssuedPolicy>>('/api/policies', { params: { page } });
  }

  getFile(policyId: number): Observable<PolicyFileDetails> {
    return this.http.get<PolicyFileDetails>(`/api/policies/${policyId}/file`);
  }

  getOverdueTasks(page: number): Observable<PageResult<OverduePostBindTask>> {
    return this.http.get<PageResult<OverduePostBindTask>>('/api/policies/post-bind-tasks/overdue', { params: { page } });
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
