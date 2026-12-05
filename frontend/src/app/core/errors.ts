import { HttpErrorResponse } from '@angular/common/http';
import { EN } from '../i18n/en';

// The API answers errors as "problem details" JSON:
//   { "status": 409, "title": "You have already asked for this item." }
// and validation errors also carry per-field messages:
//   { "status": 400, "errors": { "Phone": ["Please enter a valid 10-digit mobile number."] } }
// These helpers turn that into text we can show on screen.

/** One friendly sentence describing what went wrong. */
export function errorMessage(err: unknown): string {
  if (!(err instanceof HttpErrorResponse)) {
    return EN['error.generic'];
  }
  // 0 = no answer at all (offline). 502/503/504 = the web server or proxy in front of the
  // API could not reach it (the API itself never sends these).
  if (err.status === 0 || err.status === 502 || err.status === 503 || err.status === 504) {
    return EN['error.network'];
  }

  const body = err.error;
  // Validation errors: show the first field message (the form shows the rest next to each field).
  const fieldErrors = fieldErrorMessages(err);
  const firstField = Object.values(fieldErrors)[0];
  if (firstField) {
    return firstField;
  }
  if (body && typeof body.title === 'string' && body.title.length > 0) {
    return body.title;
  }
  if (err.status === 401) {
    return EN['error.sessionEnded'];
  }
  if (err.status === 403) {
    return EN['error.notAllowed'];
  }
  return EN['error.generic'];
}

/**
 * Per-field validation messages, keyed by the form control name.
 * The API uses C# names ("Phone", "PinCode"), our form controls use camelCase ("phone", "pinCode").
 */
export function fieldErrorMessages(err: unknown): Record<string, string> {
  const result: Record<string, string> = {};
  if (!(err instanceof HttpErrorResponse) || !err.error || !err.error.errors) {
    return result;
  }
  const errors = err.error.errors as Record<string, string[]>;
  for (const field of Object.keys(errors)) {
    const name = field.charAt(0).toLowerCase() + field.slice(1);
    result[name] = errors[field][0];
  }
  return result;
}
