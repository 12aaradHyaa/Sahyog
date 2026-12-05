import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/auth.service';
import { errorMessage, fieldErrorMessages } from '../../core/errors';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { AccountNotice } from '../../shared/account-notice';
import { AddressFields, PIN_CODE_PATTERN } from '../../shared/address-fields';
import { FieldError } from '../../shared/field-error';
import { PhonePipe } from '../../shared/phone.pipe';

/** My profile: edit my details and change my password. */
@Component({
  selector: 'app-profile',
  imports: [ReactiveFormsModule, DatePipe, TranslatePipe, FieldError, AddressFields, AccountNotice, PhonePipe],
  templateUrl: './profile.html',
})
export class Profile implements OnInit {
  protected auth = inject(AuthService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);
  private fb = inject(FormBuilder);

  protected readonly form = this.fb.group({
    fullName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(100)]],
    organisationName: [''],
    email: ['', Validators.email],
    stateId: [null as number | null, Validators.required],
    districtId: [null as number | null, Validators.required],
    area: ['', Validators.required],
    pinCode: ['', [Validators.required, Validators.pattern(PIN_CODE_PATTERN)]],
    addressLine: [''],
    showFullAddress: [false],
  });

  protected readonly passwordForm = this.fb.nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(8)]],
  });

  protected readonly isOrganisation = signal(false);
  protected readonly saving = signal(false);
  protected readonly serverErrors = signal<Record<string, string>>({});
  protected readonly error = signal('');
  protected readonly changingPassword = signal(false);
  protected readonly passwordError = signal('');

  ngOnInit(): void {
    const user = this.auth.user();
    if (!user) {
      return; // the auth guard keeps visitors away from this page
    }
    this.isOrganisation.set(user.accountType === 'Organisation');
    if (this.isOrganisation()) {
      this.form.controls.organisationName.setValidators(Validators.required);
      this.form.controls.addressLine.setValidators(Validators.required);
    }
    // Fill the form with the saved details. emitEvent: false so the district is not cleared.
    this.form.patchValue(user, { emitEvent: false });
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.error.set('');
    this.serverErrors.set({});

    const v = this.form.getRawValue();
    this.auth
      .updateProfile({
        fullName: v.fullName!.trim(),
        organisationName: this.isOrganisation() ? v.organisationName!.trim() : null,
        email: v.email?.trim() || null,
        stateId: v.stateId!,
        districtId: v.districtId!,
        area: v.area!.trim(),
        pinCode: v.pinCode!.trim(),
        addressLine: v.addressLine?.trim() || null,
        showFullAddress: this.isOrganisation() ? false : v.showFullAddress!,
      })
      .subscribe({
        next: () => {
          this.toast.success(this.translation.t('profile.saved'));
          this.saving.set(false);
        },
        error: (err) => {
          this.error.set(errorMessage(err));
          this.serverErrors.set(fieldErrorMessages(err));
          this.saving.set(false);
        },
      });
  }

  changePassword(): void {
    if (this.passwordForm.invalid) {
      this.passwordForm.markAllAsTouched();
      return;
    }
    this.changingPassword.set(true);
    this.passwordError.set('');

    const { currentPassword, newPassword } = this.passwordForm.getRawValue();
    this.auth.changePassword(currentPassword, newPassword).subscribe({
      next: () => {
        this.toast.success(this.translation.t('profile.passwordChanged'));
        this.passwordForm.reset();
        this.changingPassword.set(false);
      },
      error: (err) => {
        this.passwordError.set(errorMessage(err));
        this.changingPassword.set(false);
      },
    });
  }
}
