export interface Submission {
  id: number;
  insuredName: string;
  broker: string;
  classOfBusiness: string;
  proposedInsurerLegalEntityCode: string | null;
  limit: number;
  inceptionDate: string;
  status: string;
}
