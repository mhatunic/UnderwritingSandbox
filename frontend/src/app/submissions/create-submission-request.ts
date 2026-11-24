export interface CreateSubmissionRequest {
  insuredName: string;
  brokerId: number;
  classOfBusiness: string;
  proposedInsurerLegalEntityCode: string;
  limit: number;
  inceptionDate: string;
}
