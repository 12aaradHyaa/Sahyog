import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { Resource } from '../../core/models';
import { ResourceService } from '../../core/resource.service';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { AccountNotice } from '../../shared/account-notice';
import { TimeAgoPipe } from '../../shared/time-ago.pipe';
import { GiveTabs } from './give-tabs';

/**
 * Give Help -> My listings: everything I have listed (GET /api/resources/mine),
 * with buttons to edit, close and show again.
 */
@Component({
  selector: 'app-my-listings',
  imports: [RouterLink, TranslatePipe, TimeAgoPipe, AccountNotice, GiveTabs],
  templateUrl: './my-listings.html',
})
export class MyListings implements OnInit {
  private resources = inject(ResourceService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);
  protected auth = inject(AuthService);

  protected readonly listings = signal<Resource[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  /** Id of the listing whose Close / Show again call is running (to disable its buttons). */
  protected readonly busyId = signal<number | null>(null);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.resources.mine().subscribe({
      next: (list) => {
        this.listings.set(list);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }

  /** Closing hides the listing from Find Help. The API declines its waiting requests. */
  close(listing: Resource): void {
    const question = this.translation.t('give.closeConfirm', { title: listing.title });
    if (!window.confirm(question)) {
      return;
    }
    this.busyId.set(listing.id);
    this.resources.deactivate(listing.id).subscribe({
      next: () => {
        this.toast.success(this.translation.t('give.closed'));
        this.reloadQuietly();
      },
      error: (err) => this.failed(err),
    });
  }

  /** Show a closed listing in Find Help again. */
  reopen(listing: Resource): void {
    this.busyId.set(listing.id);
    this.resources.activate(listing.id).subscribe({
      next: () => {
        this.toast.success(this.translation.t('give.reopened'));
        this.reloadQuietly();
      },
      error: (err) => this.failed(err),
    });
  }

  /** Reloads the list after a change (closing also declines waiting requests, so counts change). */
  private reloadQuietly(): void {
    this.resources.mine().subscribe({
      next: (list) => {
        this.listings.set(list);
        this.busyId.set(null);
      },
      error: () => this.busyId.set(null),
    });
  }

  private failed(err: unknown): void {
    this.busyId.set(null);
    this.toast.error(errorMessage(err));
  }
}
