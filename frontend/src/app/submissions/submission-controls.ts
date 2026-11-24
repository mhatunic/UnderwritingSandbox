type ControlStatus = 'Passed' | 'Amber' | 'Failed' | 'NotApplicable';

export type ControlStage = 'Quote' | 'Bind' | 'NBI';

export interface SubmissionControlCheck {
  code: string;
  status: ControlStatus;
  message: string;
}

export interface SubmissionControls {
  submissionId: number;
  stage: ControlStage;
  overallStatus: ControlStatus;
  checks: SubmissionControlCheck[];
}
