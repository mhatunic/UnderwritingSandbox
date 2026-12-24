export interface RiskLocationInput {
  name: string;
  countryCode: string;
}

export interface RiskLocation extends RiskLocationInput {
  id: number;
}

export interface UpdateRiskLocationsRequest {
  version: number;
  riskLocations: (RiskLocationInput & { id: number | null })[];
}

export interface SubmissionListItem {
  id: number;
  insuredName: string;
  broker: string;
  classOfBusiness: string;
  status: string;
  inceptionDate: string;
}

export interface Submission extends SubmissionListItem {
  proposedInsurerLegalEntityCode: string | null;
  limit: number;
  version: number;
  riskLocations: RiskLocation[];
  additionalParties?: { id: number; name: string }[];
}
