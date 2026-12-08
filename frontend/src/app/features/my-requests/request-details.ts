import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { errorMessage } from '../../core/errors';
import { ResourceRequest } from '../../core/models';
import { RequestService } from '../../core/request.service';
import { TranslatePipe } from '../../i18n/translation.service';
import { PhonePipe } from '../../shared/phone.pipe';
import { RequestActions } from '../../shared/request-actions';
import { RequestHistory } from '../../shared/request-history';
import { StatusBadge } from '../../shared/status-badge';

/**
 * One request in full (GET /api/requests/{id}): the item, the giver's contact,
 * my message, the allowed buttons and the full history of status changes.
 * The API answers "not found" if the request is not mine (or for my listing),
 * so nobody can open another member's request by changing the number in the address.
 */
@Component({
  selector: 'app-request-details',
  imports: [RouterLink, DatePipe, TranslatePipe, PhonePipe, StatusBadge, RequestActions, RequestHistory],
  templateUrl: './request-details.html',
})
export class RequestDetails implements OnInit {
  private requests = inject(RequestService);

  /** The request id from the address /requests/:id. */
  readonly id = input.required({ transform: numberAttribute });

  protected readonly request = signal<ResourceRequest | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal('');

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.requests.get(this.id()).subscribe({
      next: (request) => {
        this.request.set(request);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }

  /**
   * Called by the action buttons. A successful action returns the updated request
   * (status, buttons and history), so we show it straight away. After an error
   * (null) we load the latest version from the API.
   */
  onChanged(updated: ResourceRequest | null): void {
    if (updated === null) {
      this.load();
      return;
    }
    this.request.set(updated);
  }

  /** WhatsApp chat link (wa.me needs digits only). */
  whatsAppLink(phone: string): string {
    return 'https://wa.me/' + phone.replace(/\D/g, '');
  }
}
