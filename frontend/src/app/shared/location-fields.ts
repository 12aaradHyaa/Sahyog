import { AsyncPipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormGroup, ReactiveFormsModule } from '@angular/forms';
import { District } from '../core/models';
import { ReferenceDataService } from '../core/reference-data.service';
import { TranslatePipe } from '../i18n/translation.service';
import { FieldError } from './field-error';

/**
 * State + district dropdowns, used by registration, profile, Give Help and the search filters.
 * The parent form must have "stateId" and "districtId" controls.
 * When the state changes, the district list is reloaded and the old district is cleared.
 */
@Component({
  selector: 'app-location-fields',
  imports: [ReactiveFormsModule, AsyncPipe, TranslatePipe, FieldError],
  template: `
    <div class="row g-3" [formGroup]="group()">
      <div class="col-12 col-sm-6">
        <label class="form-label" [for]="idPrefix() + 'state'">{{ 'location.state' | t }}</label>
        <select class="form-select" [id]="idPrefix() + 'state'" formControlName="stateId">
          <option [ngValue]="null">{{ (allowAny() ? 'location.anyState' : 'location.chooseState') | t }}</option>
          @for (state of states$ | async; track state.id) {
            <option [ngValue]="state.id">{{ state.name }}</option>
          }
        </select>
        <app-field-error [control]="group().controls['stateId']" message="location.stateRequired" [server]="serverErrors()['stateId']" />
      </div>
      <div class="col-12 col-sm-6">
        <label class="form-label" [for]="idPrefix() + 'district'">{{ 'location.district' | t }}</label>
        <select class="form-select" [id]="idPrefix() + 'district'" formControlName="districtId">
          <option [ngValue]="null">{{ (allowAny() ? 'location.anyDistrict' : 'location.chooseDistrict') | t }}</option>
          @for (district of districts(); track district.id) {
            <option [ngValue]="district.id">{{ district.name }}</option>
          }
        </select>
        <app-field-error [control]="group().controls['districtId']" message="location.districtRequired" [server]="serverErrors()['districtId']" />
      </div>
    </div>
  `,
})
export class LocationFields implements OnInit {
  private referenceData = inject(ReferenceDataService);
  private destroyRef = inject(DestroyRef);

  readonly group = input.required<FormGroup>();
  /** Search filters show "Any state"; forms show "Choose your state". */
  readonly allowAny = input(false);
  readonly idPrefix = input('loc-');
  readonly serverErrors = input<Record<string, string>>({});

  protected readonly states$ = this.referenceData.states$;
  protected readonly districts = signal<District[]>([]);

  ngOnInit(): void {
    const stateControl = this.group().controls['stateId'];
    const districtControl = this.group().controls['districtId'];

    // Load districts for a state that is already filled in (e.g. editing a profile).
    this.loadDistricts(stateControl.value);

    stateControl.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((stateId) => {
      districtControl.setValue(null);
      this.loadDistricts(stateId);
    });
  }

  private loadDistricts(stateId: number | null): void {
    if (!stateId) {
      this.districts.set([]);
      return;
    }
    this.referenceData.districts(stateId).subscribe((list) => this.districts.set(list));
  }
}
