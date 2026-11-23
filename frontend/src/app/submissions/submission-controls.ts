type ControlStatus = 'Passed' | 'Amber' | 'Failed' | 'NotApplicable';

export interface SubmissionControls {
  submissionId: number;
  stage: 'Quote';
  overallStatus: ControlStatus;
  checks: Array<{
    code: string;
    status: ControlStatus;
    message: string;
  }>;
}
