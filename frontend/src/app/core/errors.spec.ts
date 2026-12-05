import { HttpErrorResponse } from '@angular/common/http';
import { errorMessage, fieldErrorMessages } from './errors';

describe('error helpers', () => {
  it('shows the API title for a business rule error', () => {
    const err = new HttpErrorResponse({ status: 409, error: { status: 409, title: 'You have already asked for this item.' } });
    expect(errorMessage(err)).toBe('You have already asked for this item.');
  });

  it('shows the first field message for a validation error and maps names to camelCase', () => {
    const err = new HttpErrorResponse({
      status: 400,
      error: { title: 'One or more validation errors occurred.', errors: { PinCode: ['Please enter a 6-digit PIN code.'] } },
    });
    expect(errorMessage(err)).toBe('Please enter a 6-digit PIN code.');
    expect(fieldErrorMessages(err)).toEqual({ pinCode: 'Please enter a 6-digit PIN code.' });
  });

  it('explains a network failure in plain words', () => {
    expect(errorMessage(new HttpErrorResponse({ status: 0 }))).toContain('Cannot reach Sahyog');
    expect(errorMessage(new HttpErrorResponse({ status: 502 }))).toContain('Cannot reach Sahyog');
  });
});
