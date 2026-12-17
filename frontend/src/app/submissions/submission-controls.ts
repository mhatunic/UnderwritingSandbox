type ControlStatus = 'Passed' | 'Amber' | 'Failed' | 'NotApplicable';

export type ControlStage = 'Quote' | 'Bind' | 'NBI';

export interface SubmissionControlCheck {
  code: string;
  riskLocationId?: number | null;
  status: ControlStatus;
  message: string;
}

export interface SubmissionControls {
  submissionId: number;
  quoteId?: number | null;
  quoteOptionId?: number | null;
  stage: ControlStage;
  overallStatus: ControlStatus;
  checks: SubmissionControlCheck[];
}

export function visibleControlChecks(checks: readonly SubmissionControlCheck[]): SubmissionControlCheck[] {
  return checks.filter(check => check.code !== 'MAXIMUM_LINE_SIZE' || check.status !== 'Passed');
}
