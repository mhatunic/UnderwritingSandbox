import { Pipe, PipeTransform } from '@angular/core';

const names: Record<string, string> = {
  BROKER_APPROVAL: 'Broker approval',
  CUSTOMER_VALIDATION: 'Customer verification',
  LICENSING: 'Underwriter licensing',
  RISK_LOCATION_COUNTRY: 'Risk location country',
  SANCTIONS_SCREENING: 'Sanctions screening',
  MAXIMUM_LINE_SIZE: 'Maximum line size',
  QUOTE_PRICING: 'Quote pricing',
  UNDERWRITING_AUTHORITY: 'Underwriting authority',
};

@Pipe({ name: 'controlName' })
export class ControlName implements PipeTransform {
  transform(code: string): string {
    if (Object.hasOwn(names, code)) return names[code];
    const label = code.replaceAll('_', ' ').toLowerCase();
    return label.charAt(0).toUpperCase() + label.slice(1);
  }
}
