import { AsyncPipe } from '@angular/common';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage, fieldErrorMessages } from '../../core/errors';
import { Resource, SaveResourceBody } from '../../core/models';
import { ReferenceDataService } from '../../core/reference-data.service';
import { ResourceService } from '../../core/resource.service';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { AccountNotice } from '../../shared/account-notice';
import { AddressFields, PIN_CODE_PATTERN } from '../../shared/address-fields';
import { FieldError } from '../../shared/field-error';

/** Suggestions for the "unit" box; the giver can type anything else. */
const UNIT_SUGGESTIONS = ['packets', 'kg', 'pieces', 'bags', 'boxes', 'bottles', 'strips', 'sets', 'litres', 'pairs'];

/**
 * Give Help form, used for both a new listing (/give/new) and editing one (/give/:id/edit).
 * The checks here only help the user; the API validates everything again and only lets
 * the owner change a listing.
 */
@Component({
  selector: 'app-listing-form',
  imports: [ReactiveFormsModule, RouterLink, AsyncPipe, TranslatePipe, FieldError, AddressFields, AccountNotice],
  templateUrl: './listing-form.html',
  styles: `
    .category-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(140px, 1fr));
      gap: 0.5rem;
    }
    .category-grid .btn {
      height: 100%;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 0.25rem;
      font-size: 0.9rem;
    }
    .category-grid .btn i {
      font-size: 1.4rem;
    }
  `,
})
export class ListingForm implements OnInit {
  private resources = inject(ResourceService);
  private router = inject(Router);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);
  protected auth = inject(AuthService);
  protected categories$ = inject(ReferenceDataService).categories$;
  protected readonly units = UNIT_SUGGESTIONS;

  /** From the address /give/:id/edit. Missing for a new listing. */
  readonly id = input(undefined, { transform: (value: unknown) => (value ? numberAttribute(value) : undefined) });

  protected readonly form = inject(FormBuilder).group({
    categoryId: [null as number | null, Validators.required],
    title: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(100)]],
    description: ['', Validators.maxLength(1000)],
    quantity: [null as number | null, [Validators.required, Validators.min(1), Validators.max(10000)]],
    unit: ['', [Validators.required, Validators.maxLength(30)]],
    stateId: [null as number | null, Validators.required],
    districtId: [null as number | null, Validators.required],
    area: ['', Validators.required],
    pinCode: ['', [Validators.required, Validators.pattern(PIN_CODE_PATTERN)]],
    addressLine: ['', Validators.maxLength(250)],
  });

  protected readonly isEdit = signal(false);
  protected readonly loading = signal(false);
  protected readonly loadError = signal('');
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly serverErrors = signal<Record<string, string>>({});
  /** True when the API refused the save because the listing changed meanwhile (409). */
  protected readonly changedMeanwhile = signal(false);
  /** The version of the listing this form was filled from (sent back on save). */
  private version: string | null = null;

  ngOnInit(): void {
    const id = this.id();
    if (id) {
      this.isEdit.set(true);
      // When editing, 0 is allowed ("none left for now"); a new listing needs at least 1.
      this.form.controls.quantity.setValidators([Validators.required, Validators.min(0), Validators.max(10000)]);
      this.loadListing(id);
      return;
    }
    // New listing: start with the giver's own location from their profile.
    const user = this.auth.user();
    if (user) {
      this.form.patchValue(
        { stateId: user.stateId, districtId: user.districtId, area: user.area, pinCode: user.pinCode },
        { emitEvent: false },
      );
    }
  }

  /** Edit: fill the form from GET /api/resources/{id}. */
  loadListing(id: number): void {
    this.loading.set(true);
    this.loadError.set('');
    this.resources.get(id).subscribe({
      next: (listing) => {
        if (!listing.isMine) {
          // The API would refuse the save anyway (403); say it plainly here.
          this.loadError.set(this.translation.t('give.notYours'));
        } else {
          this.fill(listing);
        }
        this.loading.set(false);
      },
      error: (err) => {
        this.loadError.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }

  /** After a 409: load the latest numbers into the form (keeps nothing else the user typed). */
  reloadLatest(): void {
    this.changedMeanwhile.set(false);
    this.error.set('');
    this.loadListing(this.id()!);
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.error.set('');
    this.serverErrors.set({});
    this.changedMeanwhile.set(false);

    const v = this.form.getRawValue();
    const body: SaveResourceBody = {
      categoryId: v.categoryId!,
      title: v.title!.trim(),
      description: v.description?.trim() || null,
      quantity: Number(v.quantity),
      unit: v.unit!.trim(),
      stateId: v.stateId!,
      districtId: v.districtId!,
      area: v.area!.trim(),
      pinCode: v.pinCode!.trim(),
      addressLine: v.addressLine?.trim() || null,
      version: this.version,
    };

    const id = this.id();
    const call = id ? this.resources.update(id, body) : this.resources.create(body);
    call.subscribe({
      next: () => {
        this.toast.success(this.translation.t(id ? 'give.saved' : 'give.created'));
        this.router.navigateByUrl('/give');
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.serverErrors.set(fieldErrorMessages(err));
        this.changedMeanwhile.set(err.status === 409);
        this.saving.set(false);
      },
    });
  }

  private fill(listing: Resource): void {
    this.version = listing.version;
    // The API shows the listing's own pickup address, or else the profile address.
    // If it is just the profile address, leave the box empty so it is not copied into the listing.
    const profileAddress = this.auth.user()?.addressLine ?? null;
    const ownAddress = listing.provider.addressLine === profileAddress ? '' : listing.provider.addressLine;
    this.form.patchValue(
      {
        categoryId: listing.categoryId,
        title: listing.title,
        description: listing.description,
        quantity: listing.quantityAvailable,
        unit: listing.unit,
        stateId: listing.stateId,
        districtId: listing.districtId,
        area: listing.area,
        pinCode: listing.pinCode,
        addressLine: ownAddress,
      },
      { emitEvent: false },
    );
  }
}
