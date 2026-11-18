export interface BrokerCheckResponse {
  brokerId: number;
  region: string;
  stage: 'Quote' | 'Bind';
  status: 'Passed' | 'Amber' | 'Failed';
  message: string;
}
