import { Component, computed, input } from '@angular/core';
import { RequestStatus } from '../core/models';
import { TranslatePipe } from '../i18n/translation.service';

/** Coloured label for a request status, e.g. a green "Completed". */
@Component({
  selector: 'app-status-badge',
  imports: [TranslatePipe],
  template: `<span class="badge rounded-pill status-badge" [class]="colour()">{{
    'status.' + status() | t
  }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<RequestStatus>();

  // Colour only helps; the words always say the status too.
  protected readonly colour = computed(() => {
    switch (this.status()) {
      case 'Pending':
        return 'text-bg-warning';
      case 'Approved':
      case 'HandedOver':
        return 'text-bg-info';
      case 'Completed':
        return 'text-bg-success';
      case 'Disputed':
      case 'Unconfirmed':
        return 'text-bg-danger';
      default:
        return 'text-bg-secondary'; // Rejected, Cancelled, Expired, ClosedNotReceived
    }
  });
}
