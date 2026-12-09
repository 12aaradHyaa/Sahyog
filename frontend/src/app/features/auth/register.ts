import { Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage, fieldErrorMessages } from '../../core/errors';
import { AccountType, RegisterBody } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { AddressFields, PIN_CODE_PATTERN } from '../../shared/address-fields';
import { FieldError } from '../../shared/field-error';
import { safeReturnUrl } from './return-url';

/**
 * Create an account. A person can start giving and asking straight away;
 * an organisation waits for an admin to verify it.
 * The checks here only help the user fill the form; the API validates everything again.
 */
@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink, TranslatePipe, FieldError, AddressFields],
  templateUrl: './register.html',
  styles: `
    .type-option {
      cursor: pointer;
      border: 2px solid #dee2e6;
    }
    .type-option.selected {
      border-color: var(--sahyog-green);
      background: var(--sahyog-green-light);
    }
  `,
})
export class Register {
  private auth = inject(AuthService);
  private router = inject(Router);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);

  /** Page to return to after joining, e.g. the item the visitor wanted to ask for (?returnUrl=). */
  readonly returnUrl = input<string>();

  protected readonly form = inject(FormBuilder).group({
    accountType: ['Individual' as AccountType],
    fullName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(100)]],
    organisationName: [''],
    phone: ['', Validators.required],
    email: ['', Validators.email],
    password: ['', [Validators.required, Validators.minLength(8)]],
    stateId: [null as number | null, Validators.required],
    districtId: [null as number | null, Validators.required],
    area: ['', Validators.required],
    pinCode: ['', [Validators.required, Validators.pattern(PIN_CODE_PATTERN)]],
    addressLine: [''],
    showFullAddress: [false],
  });

  protected readonly isOrganisation = signal(false);
  protected readonly working = signal(false);
  protected readonly error = signal('');
  protected readonly serverErrors = signal<Record<string, string>>({});

  /** Switching between "A person" and "An organisation" changes which fields are required. */
  chooseType(type: AccountType): void {
    this.form.controls.accountType.setValue(type);
    const isOrg = type === 'Organisation';
    this.isOrganisation.set(isOrg);

    const orgFields = [this.form.controls.organisationName, this.form.controls.addressLine];
    for (const control of orgFields) {
      control.setValidators(isOrg ? Validators.required : null);
      control.updateValueAndValidity();
    }
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.working.set(true);
    this.error.set('');
    this.serverErrors.set({});

    const v = this.form.getRawValue();
    const isOrg = v.accountType === 'Organisation';
    const body: RegisterBody = {
      accountType: v.accountType!,
      fullName: v.fullName!.trim(),
      organisationName: isOrg ? v.organisationName!.trim() : null,
      phone: v.phone!.trim(),
      email: v.email?.trim() || null,
      password: v.password!,
      stateId: v.stateId!,
      districtId: v.districtId!,
      area: v.area!.trim(),
      pinCode: v.pinCode!.trim(),
      addressLine: v.addressLine?.trim() || null,
      // Organisation addresses are always shown; only individuals choose.
      showFullAddress: isOrg ? false : v.showFullAddress!,
    };

    this.auth.register(body).subscribe({
      next: (res) => {
        const message = isOrg
          ? this.translation.t('register.orgWelcome')
          : this.translation.t('register.welcome', { name: res.user.displayName });
        this.toast.success(message);
        // A person can ask straight away, so they go back to the item they came from (if any).
        // An organisation cannot act until verified, so it goes to its profile, which says so.
        this.router.navigateByUrl(isOrg ? '/profile' : safeReturnUrl(this.returnUrl()));
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.serverErrors.set(fieldErrorMessages(err));
        this.working.set(false);
      },
    });
  }
}
