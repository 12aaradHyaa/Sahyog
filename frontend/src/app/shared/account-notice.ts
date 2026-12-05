import { Component, inject } from '@angular/core';
import { AuthService } from '../core/auth.service';
import { TranslatePipe } from '../i18n/translation.service';

/**
 * Explains why a logged-in user cannot give or ask for items yet.
 * The API tells us this with "canParticipate" and "organisationStatus"; we only display it.
 */
@Component({
  selector: 'app-account-notice',
  imports: [TranslatePipe],
  template: `
    @if (auth.user(); as user) {
      @if (!user.canParticipate) {
        @if (user.organisationStatus === 'Pending') {
          <div class="alert alert-warning d-flex gap-2" role="status">
            <i class="bi bi-hourglass-split"></i>
            <span>{{ 'org.pending' | t }}</span>
          </div>
        } @else if (user.organisationStatus === 'Rejected') {
          <div class="alert alert-danger" role="status">
            <div class="fw-semibold">{{ 'org.rejected' | t }}</div>
            @if (user.organisationReviewNote) {
              <div>{{ 'org.rejectedNote' | t: { note: user.organisationReviewNote } }}</div>
            }
          </div>
        } @else {
          <div class="alert alert-danger" role="status">{{ 'account.blocked' | t }}</div>
        }
      }
    }
  `,
})
export class AccountNotice {
  protected auth = inject(AuthService);
}
