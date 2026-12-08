import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { AdminService, AdminUserSearch } from '../../core/admin.service';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { AdminUser } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { PhonePipe } from '../../shared/phone.pipe';
import { AdminTabs } from './admin-tabs';

const PAGE_SIZE = 20;

/** Which accounts to list: everyone, only blocked ones, or only active ones. */
type BlockedFilter = 'all' | 'blocked' | 'active';

/**
 * Admin -> Users (GET /api/admin/users?search=&blocked=). Search by name, organisation or
 * phone; block an account (with a reason) or unblock it. The API never sends passwords or
 * login tokens, and it checks every action again (for example, an admin cannot block themself).
 */
@Component({
  selector: 'app-admin-users',
  imports: [FormsModule, DatePipe, TranslatePipe, PhonePipe, AdminTabs],
  templateUrl: './users.html',
})
export class AdminUsers implements OnInit {
  private admin = inject(AdminService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);
  protected auth = inject(AuthService);

  protected searchText = '';
  protected blockedFilter: BlockedFilter = 'all';

  protected readonly items = signal<AdminUser[]>([]);
  protected readonly hasMore = signal(false);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly actionError = signal('');
  protected readonly workingId = signal<string | null>(null);
  /** Id of the account whose "reason for blocking" box is open. */
  protected readonly blockingId = signal<string | null>(null);
  protected reason = '';
  private page = 1;

  ngOnInit(): void {
    this.load(false);
  }

  /** The Search button and the filter dropdown. */
  search(): void {
    this.page = 1;
    this.load(false);
  }

  loadMore(): void {
    this.page++;
    this.load(true);
  }

  startBlock(user: AdminUser): void {
    this.actionError.set('');
    this.reason = '';
    this.blockingId.set(user.id);
  }

  confirmBlock(user: AdminUser): void {
    const question = this.translation.t('admin.users.confirmBlock', { name: user.displayName });
    if (!window.confirm(question)) {
      return;
    }
    this.run(user, this.admin.block(user.id, this.reason.trim()), 'admin.users.blocked');
  }

  unblock(user: AdminUser): void {
    const question = this.translation.t('admin.users.confirmUnblock', { name: user.displayName });
    if (!window.confirm(question)) {
      return;
    }
    this.run(user, this.admin.unblock(user.id), 'admin.users.unblocked');
  }

  /** Sends one action, then shows a message and loads the list again from the first page. */
  private run(user: AdminUser, action: Observable<void>, doneKey: string): void {
    this.workingId.set(user.id);
    this.actionError.set('');
    action.subscribe({
      next: () => {
        this.workingId.set(null);
        this.blockingId.set(null);
        this.toast.success(this.translation.t(doneKey, { name: user.displayName }));
        this.search();
      },
      error: (err) => {
        this.workingId.set(null);
        this.actionError.set(errorMessage(err));
        this.search();
      },
    });
  }

  private load(append: boolean): void {
    const criteria: AdminUserSearch = { search: this.searchText.trim(), page: this.page, pageSize: PAGE_SIZE };
    if (this.blockedFilter === 'blocked') {
      criteria.blocked = true;
    } else if (this.blockedFilter === 'active') {
      criteria.blocked = false;
    }

    this.loading.set(true);
    this.error.set('');
    this.admin.users(criteria).subscribe({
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
