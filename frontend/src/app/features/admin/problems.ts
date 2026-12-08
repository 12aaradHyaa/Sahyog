import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AdminService } from '../../core/admin.service';
import { errorMessage } from '../../core/errors';
import { ResourceRequest } from '../../core/models';
import { RequestService } from '../../core/request.service';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { PhonePipe } from '../../shared/phone.pipe';
import { RequestHistory } from '../../shared/request-history';
import { StatusBadge } from '../../shared/status-badge';
import { AdminTabs } from './admin-tabs';

/**
 * Admin -> Problems: requests that need a decision (GET /api/admin/requests?needsReview=true).
 * These are "Problem reported" (the receiver said "I did not receive it") and "Not confirmed"
 * (handed over but not confirmed within 7 days).
 *
 * "Review" loads the full request with its history (GET /api/requests/{id}), so the admin can
 * read the reason given. The decision form only appears when the API lists "admin-resolve" in
 * allowedActions. The two outcomes are the only ones the API supports: received (-> Completed)
 * or not received (-> Closed - not received), each with a required reason.
 */
@Component({
  selector: 'app-admin-problems',
  imports: [FormsModule, DatePipe, TranslatePipe, PhonePipe, StatusBadge, RequestHistory, AdminTabs],
  templateUrl: './problems.html',
})
export class AdminProblems implements OnInit {
  private admin = inject(AdminService);
  private requests = inject(RequestService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);

  protected readonly items = signal<ResourceRequest[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly loading = signal(true);
  protected readonly error = signal('');

  /** The request opened for review, with its history (only one at a time). */
  protected readonly openRequest = signal<ResourceRequest | null>(null);
  protected readonly openingId = signal<number | null>(null);
  protected readonly reviewError = signal('');
  protected readonly working = signal(false);

  /** The decision form: which outcome, and why. */
  protected outcome: 'received' | 'not-received' | null = null;
  protected reason = '';

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.admin.requestsNeedingReview(1, 50).subscribe({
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

  /** "Review": load the full request with its history. */
  review(request: ResourceRequest): void {
    this.openingId.set(request.id);
    this.reviewError.set('');
    this.outcome = null;
    this.reason = '';
    this.requests.get(request.id).subscribe({
      next: (details) => {
        this.openRequest.set(details);
        this.openingId.set(null);
      },
      error: (err) => {
        this.reviewError.set(errorMessage(err));
        this.openingId.set(null);
      },
    });
  }

  closeReview(): void {
    this.openRequest.set(null);
    this.reviewError.set('');
  }

  /** "Close this case": confirm, send the decision, then load the list again. */
  resolve(request: ResourceRequest): void {
    if (this.outcome === null || !this.reason.trim()) {
      return;
    }
    const itemWasReceived = this.outcome === 'received';
    const question = this.translation.t(itemWasReceived ? 'admin.problems.confirmReceived' : 'admin.problems.confirmNotReceived', {
      title: request.resource.title,
      name: request.requester.displayName,
    });
    if (!window.confirm(question)) {
      return;
    }

    this.working.set(true);
    this.reviewError.set('');
    this.admin.resolve(request.id, itemWasReceived, this.reason.trim()).subscribe({
      next: () => {
        this.working.set(false);
        this.openRequest.set(null);
        this.toast.success(this.translation.t('admin.problems.resolved'));
        this.load();
      },
      error: (err) => {
        // For example the reason was missing, or another admin already closed this case
        this.working.set(false);
        this.reviewError.set(errorMessage(err));
        this.load();
      },
    });
  }
}
