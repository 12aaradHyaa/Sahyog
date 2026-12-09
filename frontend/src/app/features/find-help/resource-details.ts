import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { Resource } from '../../core/models';
import { RequestService } from '../../core/request.service';
import { ResourceService } from '../../core/resource.service';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { AccountNotice } from '../../shared/account-notice';
import { PhonePipe } from '../../shared/phone.pipe';

/**
 * One listing: full details, the giver's contact (only what the API sends) and the
 * "Ask for this item" form.
 *
 * The page never decides privacy itself. For a visitor (or an organisation still being checked)
 * the API leaves out the phone number and address and sets contactHidden, so there is nothing
 * to hide here. The template picks one box from the API's answer: "This is your listing",
 * "You have asked", "Log in / Join Sahyog" (with returnUrl back to this page), the organisation
 * notice, or the request form.
 */
@Component({
  selector: 'app-resource-details',
  imports: [ReactiveFormsModule, RouterLink, DatePipe, TranslatePipe, PhonePipe, AccountNotice],
  templateUrl: './resource-details.html',
})
export class ResourceDetails implements OnInit {
  private resources = inject(ResourceService);
  private requests = inject(RequestService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);
  private router = inject(Router);
  protected auth = inject(AuthService);

  /** The listing id from the address /find/:id. */
  readonly id = input.required({ transform: numberAttribute });

  protected readonly resource = signal<Resource | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal('');

  protected readonly requestForm = inject(FormBuilder).nonNullable.group({
    quantity: [1, [Validators.required, Validators.min(1)]],
    message: ['', Validators.maxLength(500)],
  });
  protected readonly sending = signal(false);
  protected readonly requestError = signal('');

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set('');
    this.resources.get(this.id()).subscribe({
      next: (resource) => {
        this.show(resource);
        this.loading.set(false);
      },
      error: (err) => {
        this.loadError.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }

  /** The + and - buttons next to the quantity box. */
  changeQuantity(step: number): void {
    const max = this.resource()?.quantityAvailable ?? 1;
    const current = Number(this.requestForm.controls.quantity.value) || 0;
    const next = Math.min(Math.max(current + step, 1), max);
    this.requestForm.controls.quantity.setValue(next);
  }

  /** Link that returns to this page after logging in. */
  loginLink(): { returnUrl: string } {
    return { returnUrl: this.router.url };
  }

  /** WhatsApp chat link for the giver's number (wa.me needs digits only). */
  whatsAppLink(phone: string): string {
    return 'https://wa.me/' + phone.replace(/\D/g, '');
  }

  sendRequest(): void {
    const resource = this.resource();
    if (!resource) {
      return;
    }
    if (this.requestForm.invalid) {
      this.requestForm.markAllAsTouched();
      return;
    }
    this.sending.set(true);
    this.requestError.set('');

    const { quantity, message } = this.requestForm.getRawValue();
    this.requests.create(resource.id, Number(quantity), message.trim() || null).subscribe({
      next: () => {
        this.toast.success(this.translation.t('details.requestSent'));
        this.sending.set(false);
        this.requestForm.reset();
        // Reload: the API now returns myOpenRequestId, so the page shows "You have asked for this item".
        this.refreshQuietly();
      },
      error: (err) => {
        // For example: already asked, 5 requests waiting, or someone else took the last items.
        this.requestError.set(errorMessage(err));
        this.sending.set(false);
        // Quantity may have changed meanwhile, so show the latest numbers.
        this.refreshQuietly();
      },
    });
  }

  /** Reloads the listing without the loading spinner (keeps any message on screen). */
  private refreshQuietly(): void {
    this.resources.get(this.id()).subscribe({
      next: (resource) => this.show(resource),
      error: () => {},
    });
  }

  private show(resource: Resource): void {
    this.resource.set(resource);
    // You cannot ask for more than is available right now (the API checks this again).
    this.requestForm.controls.quantity.setValidators([
      Validators.required,
      Validators.min(1),
      Validators.max(resource.quantityAvailable),
    ]);
    this.requestForm.controls.quantity.updateValueAndValidity();
  }
}
