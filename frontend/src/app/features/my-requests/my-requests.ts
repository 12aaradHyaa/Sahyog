import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { errorMessage } from '../../core/errors';
import { RequestListFilter, ResourceRequest } from '../../core/models';
import { RequestService } from '../../core/request.service';
import { TranslatePipe } from '../../i18n/translation.service';
import { RequestActions } from '../../shared/request-actions';
import { StatusBadge } from '../../shared/status-badge';

const PAGE_SIZE = 20;

/**
 * My Requests: everything I have asked for (GET /api/requests/mine).
 * The API only returns the logged-in member's own requests, and for each one it says
 * which buttons to show (allowedActions). This page never decides that itself.
 */
@Component({
  selector: 'app-my-requests',
  imports: [RouterLink, DatePipe, TranslatePipe, StatusBadge, RequestActions],
  templateUrl: './my-requests.html',
})
export class MyRequests implements OnInit {
  private requests = inject(RequestService);

  protected readonly filters: RequestListFilter[] = ['Open', 'Closed', 'All'];
  protected readonly filter = signal<RequestListFilter>('Open');
  protected readonly items = signal<ResourceRequest[]>([]);
  protected readonly hasMore = signal(false);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  private page = 1;

  ngOnInit(): void {
    this.load(false);
  }

  /** In progress / Finished / All. */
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

  /**
   * Called by the action buttons. After a successful action the API sends the updated
   * request (new status, new allowedActions), which replaces the old one straight away.
   * Then the current tab is loaded again, because the request may now belong to the
   * other tab (for example Completed or Cancelled moves from "In progress" to "Finished").
   * The API decides which requests are in progress, so we do not repeat that rule here.
   * After an error (null) we also reload, so the screen shows the latest state.
   */
  onChanged(updated: ResourceRequest | null): void {
    if (updated !== null) {
      this.items.update((list) => list.map((item) => (item.id === updated.id ? updated : item)));
    }
    this.reload();
  }

  private load(append: boolean): void {
    this.loading.set(true);
    this.error.set('');
    this.requests.mine(this.filter(), this.page, PAGE_SIZE).subscribe({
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
}
