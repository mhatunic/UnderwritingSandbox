import { NonNullableFormBuilder, ValidatorFn, Validators } from '@angular/forms';

import { RiskLocationInput } from './submission';

export const notWhitespaceOnly: ValidatorFn = (control) => {
  const value = control.value;
  return typeof value === 'string' && value.length > 0 && value.trim().length === 0
    ? { whitespaceOnly: true }
    : null;
};

export function riskLocationFields(builder: NonNullableFormBuilder, location?: RiskLocationInput) {
  return {
    name: builder.control(location?.name ?? '', [Validators.required, notWhitespaceOnly]),
    countryCode: builder.control(location?.countryCode ?? '', [
      Validators.required, Validators.pattern(/^\s*[a-zA-Z]{2}\s*$/),
    ]),
  };
}
