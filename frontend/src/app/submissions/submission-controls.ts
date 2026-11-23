type ControlStatus = 'Passed' | 'Amber' | 'Failed';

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
