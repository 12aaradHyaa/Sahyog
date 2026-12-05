import { Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { TranslatePipe } from '../../i18n/translation.service';
import { FieldError } from '../../shared/field-error';

/** Log in with mobile number and password. */
@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, TranslatePipe, FieldError],
  templateUrl: './login.html',
})
export class Login {
  private auth = inject(AuthService);
  private router = inject(Router);

  /** Page to return to after login, e.g. /find/12 (comes from ?returnUrl= in the address). */
  readonly returnUrl = input<string>();

  protected readonly form = inject(FormBuilder).nonNullable.group({
    phone: ['', Validators.required],
    password: ['', Validators.required],
  });
  protected readonly working = signal(false);
  protected readonly error = signal('');
  protected readonly showPassword = signal(false);

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.working.set(true);
    this.error.set('');

    const { phone, password } = this.form.getRawValue();
    this.auth.login(phone, password).subscribe({
      next: () => this.router.navigateByUrl(this.safeReturnUrl()),
      error: (err) => {
        // The API decides the message (wrong password, account locked for 5 minutes, ...).
        this.error.set(errorMessage(err));
        this.working.set(false);
      },
    });
  }

  /** Only go back to a page inside this app (never to another website). */
  private safeReturnUrl(): string {
    const url = this.returnUrl();
    return url && url.startsWith('/') && !url.startsWith('//') ? url : '/';
  }
}
