import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { HistoryEntry } from '../core/models';
import { TranslatePipe } from '../i18n/translation.service';

/**
 * Every status change of a request, oldest first: what happened, who did it, when,
 * and the note they wrote (for example the reason for "I did not receive it").
 * Used on My Requests details and on the admin Problems page.
 */
@Component({
  selector: 'app-request-history',
  imports: [DatePipe, TranslatePipe],
  template: `
    <ol class="list-unstyled mb-0">
      @for (h of history(); track $index) {
        <li class="border-start border-3 ps-3 pb-2">
          <div class="fw-semibold">{{ 'status.' + h.toStatus | t }}</div>
          <div class="small text-secondary">{{ h.changedBy }} · {{ h.changedAt | date: 'd MMM y, h:mm a' }}</div>
          @if (h.note) {
            <div class="small fst-italic">"{{ h.note }}"</div>
          }
        </li>
      }
    </ol>
  `,
})
export class RequestHistory {
  readonly history = input.required<HistoryEntry[]>();
}
