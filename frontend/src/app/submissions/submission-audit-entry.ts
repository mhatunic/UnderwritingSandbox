import { SubmissionControlCheck } from './submission-controls';

export interface SubmissionAuditEntry {
  eventId: string;
  submissionId: number;
  eventType: string;
  version: number;
  occurredAt: string;
  actorId: string;
  payload: {
    brokerId?: number;
    quoteId?: number | null;
    quoteOptionId?: number | null;
    bindRequestId?: number | null;
    policyId?: number;
    classOfBusiness?: string;
    region?: string;
    boundLimit?: number;
    stage?: string;
    overallStatus?: SubmissionControlCheck['status'];
    checks?: SubmissionControlCheck[];
  };
}
