import { Component, input } from '@angular/core';
import { FormGroup, ReactiveFormsModule } from '@angular/forms';
import { TranslatePipe } from '../i18n/translation.service';
import { FieldError } from './field-error';
import { LocationFields } from './location-fields';

/** PIN code: 6 digits, not starting with 0 (same pattern as the API). */
export const PIN_CODE_PATTERN = /^[1-9][0-9]{5}$/;

/**
 * State, district, area, PIN code and full address: the location block used by
 * registration, the profile page and the Give Help form.
 * The parent form must have stateId, districtId, area, pinCode and addressLine controls.
 */
@Component({
  selector: 'app-address-fields',
  imports: [ReactiveFormsModule, TranslatePipe, FieldError, LocationFields],
  template: `
    <app-location-fields [group]="group()" [serverErrors]="serverErrors()" />
    <div class="row g-3 mt-0" [formGroup]="group()">
      <div class="col-12 col-sm-7">
        <label class="form-label" for="area">{{ 'location.area' | t }}</label>
        <input id="area" class="form-control" formControlName="area" autocomplete="address-level3" />
        <app-field-error [control]="group().controls['area']" message="location.areaRequired" [server]="serverErrors()['area']" />
      </div>
      <div class="col-12 col-sm-5">
        <label class="form-label" for="pinCode">{{ 'location.pinCode' | t }}</label>
        <input id="pinCode" class="form-control" formControlName="pinCode" inputmode="numeric"
               maxlength="6" autocomplete="postal-code" />
        <app-field-error [control]="group().controls['pinCode']" message="location.pinCodeInvalid" [server]="serverErrors()['pinCode']" />
      </div>
      <div class="col-12">
        <label class="form-label" for="addressLine">
          {{ 'location.address' | t }}
          @if (!addressRequired()) {
            <span class="text-secondary fw-normal">({{ 'common.optional' | t }})</span>
          }
        </label>
        <textarea id="addressLine" class="form-control" rows="2" formControlName="addressLine"
                  autocomplete="street-address"></textarea>
        @if (addressHelp()) {
          <div class="form-text">{{ addressHelp() | t }}</div>
        }
        <app-field-error [control]="group().controls['addressLine']" message="location.addressRequired" [server]="serverErrors()['addressLine']" />
      </div>
    </div>
  `,
})
export class AddressFields {
  readonly group = input.required<FormGroup>();
  readonly serverErrors = input<Record<string, string>>({});
  readonly addressRequired = input(false);
  /** Translation key of a hint under the address box (optional). */
  readonly addressHelp = input('');
}
