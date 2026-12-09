import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { errorMessage } from '../../core/errors';
import { RequestListFilter, ResourceRequest } from '../../core/models';
import { RequestService } from '../../core/request.service';
import { TranslatePipe } from '../../i18n/translation.service';
import { PhonePipe } from '../../shared/phone.pipe';
import { RequestActions } from '../../shared/request-actions';
import { StatusBadge } from '../../shared/status-badge';
import { GiveTabs } from './give-tabs';

const PAGE_SIZE = 20;

/**
 * Give Help -> Requests for my items (GET /api/requests/incoming).
 * The API only returns requests for listings I own, hides the requester's phone until I
 * approve, and tells us which buttons to show (allowedActions).
 */
@Component({
  selector: 'app-incoming-requests',
  imports: [RouterLink, DatePipe, TranslatePipe, PhonePipe, StatusBadge, RequestActions, GiveTabs],
  templateUrl: './incoming-requests.html',
})
export class IncomingRequests {
  private requests = inject(RequestService);

  /** Optional ?resourceId= : show the requests of one listing only. */
  readonly resourceId = input(null, { transform: (value: unknown) => (value ? numberAttribute(value) : null) });
  /** Optional ?filter= : Open (default), Closed or All. */
  readonly filterParam = input<string | undefined>(undefined, { alias: 'filter' });

  protected readonly filters: RequestListFilter[] = ['Open', 'Closed', 'All'];
  protected readonly filter = signal<RequestListFilter>('Open');
  protected readonly items = signal<ResourceRequest[]>([]);
  protected readonly hasMore = signal(false);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  private page = 1;

  constructor() {
    // Load the list when the page opens, and again whenever ?resourceId= or ?filter= in the address changes.
    // An effect re-runs whenever a signal it READ has changed. So we read the two address inputs here
    // (resourceId is read only for that reason; load() uses its value later).
    // Everything inside untracked() is NOT watched: otherwise the signals read inside load()
    // (such as this.filter()) would also trigger this effect and reload the list at the wrong times.
    effect(() => {
      const fromAddress = this.filterParam();
      this.resourceId();
      untracked(() => {
        this.filter.set(fromAddress === 'Closed' || fromAddress === 'All' ? fromAddress : 'Open');
        this.page = 1;
        this.load(false);
      });
    });
  }

  chooseFilter(filter: RequestListFilter): void {
    this.filter.set(filter);
    this.page = 1;
    this.load(false);
  }

  loadMore(): void {
    this.page++;
    this.load(true);
  }

  reload(): void {
    this.page = 1;
    this.load(false);
  }

  /** Called by the action buttons: put the updated request in the list, or reload after an error. */
  onChanged(updated: ResourceRequest | null): void {
    if (updated === null) {
      this.reload();
      return;
    }
    this.items.update((list) => list.map((item) => (item.id === updated.id ? updated : item)));
  }

  private load(append: boolean): void {
    this.loading.set(true);
    this.error.set('');
    this.requests.incoming(this.filter(), this.resourceId(), this.page, PAGE_SIZE).subscribe({
      next: (result) => {
        this.items.set(append ? [...this.items(), ...result.items] : result.items);
        this.hasMore.set(result.hasMore);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
        if (append) {
          this.page--;
        }
      },
    });
  }

  /** WhatsApp chat link (wa.me needs digits only). */
  whatsAppLink(phone: string): string {
    return 'https://wa.me/' + phone.replace(/\D/g, '');
  }
}
