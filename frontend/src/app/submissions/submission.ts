export interface RiskLocationInput {
  name: string;
  countryCode: string;
}

export interface RiskLocation extends RiskLocationInput {
  id: number;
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
  riskLocations: RiskLocation[];
}
