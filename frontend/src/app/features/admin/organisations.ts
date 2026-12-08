import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { AdminService } from '../../core/admin.service';
import { errorMessage } from '../../core/errors';
import { AdminUser } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { PhonePipe } from '../../shared/phone.pipe';
import { AdminTabs } from './admin-tabs';

/**
 * Admin -> Organisations: organisations waiting to be checked
 * (GET /api/admin/users?organisationStatus=Pending). The admin approves one, or rejects it
 * with a reason that the organisation will see. After each action the list is loaded again.
 */
@Component({
  selector: 'app-admin-organisations',
  imports: [FormsModule, DatePipe, TranslatePipe, PhonePipe, AdminTabs],
  templateUrl: './organisations.html',
})
export class AdminOrganisations implements OnInit {
  private admin = inject(AdminService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);

  protected readonly items = signal<AdminUser[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  /** The API's message when an approve/reject did not work. */
  protected readonly actionError = signal('');
  /** Id of the organisation being approved or rejected right now (its buttons are disabled). */
  protected readonly workingId = signal<string | null>(null);
  /** Id of the organisation whose "reason for rejecting" box is open. */
  protected readonly rejectingId = signal<string | null>(null);
  protected reason = '';

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.admin.users({ organisationStatus: 'Pending', pageSize: 50 }).subscribe({
      next: (result) => {
        this.items.set(result.items);
        this.totalCount.set(result.totalCount);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }

  approve(org: AdminUser): void {
    const question = this.translation.t('admin.org.confirmApprove', { name: org.displayName });
    if (!window.confirm(question)) {
      return;
    }
    this.run(org, this.admin.verifyOrganisation(org.id), 'admin.org.approved');
  }

  startReject(org: AdminUser): void {
    this.actionError.set('');
    this.reason = '';
    this.rejectingId.set(org.id);
  }

  confirmReject(org: AdminUser): void {
    const question = this.translation.t('admin.org.confirmReject', { name: org.displayName });
    if (!window.confirm(question)) {
      return;
    }
    this.run(org, this.admin.rejectOrganisation(org.id, this.reason.trim()), 'admin.org.rejected');
  }

  /** Sends one action, then shows a message and loads the list again. */
  private run(org: AdminUser, action: Observable<void>, doneKey: string): void {
    this.workingId.set(org.id);
    this.actionError.set('');
    action.subscribe({
      next: () => {
        this.workingId.set(null);
        this.rejectingId.set(null);
        this.toast.success(this.translation.t(doneKey, { name: org.displayName }));
        this.load();
      },
      error: (err) => {
        // For example the reason was missing, or someone else already checked this organisation
        this.workingId.set(null);
        this.actionError.set(errorMessage(err));
        this.load();
      },
    });
  }
}
