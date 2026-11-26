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

export interface Submission {
  id: number;
  insuredName: string;
  broker: string;
  classOfBusiness: string;
  proposedInsurerLegalEntityCode: string | null;
  limit: number;
  inceptionDate: string;
  status: string;
  version: number;
  riskLocations: RiskLocation[];
  additionalParties?: { id: number; name: string }[];
}
