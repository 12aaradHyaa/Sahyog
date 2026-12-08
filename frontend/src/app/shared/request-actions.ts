import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { errorMessage } from '../core/errors';
import { RequestAction, ResourceRequest } from '../core/models';
import { RequestService } from '../core/request.service';
import { ToastService } from '../core/toast.service';
import { TranslatePipe, TranslationService } from '../i18n/translation.service';

// Member actions this component can run. Admin actions (admin-cancel, admin-resolve)
// use different endpoints and live on the admin pages.
const MEMBER_ACTIONS: RequestAction[] = ['approve', 'handed-over', 'received', 'reject', 'cancel', 'not-received'];

// Actions that open a box for a short note (a reason) before they are sent.
const NOTE_ACTIONS: RequestAction[] = ['reject', 'cancel', 'not-received'];

// Actions that change things for the other person, so we ask "Are you sure?" first.
const CONFIRM_ACTIONS: RequestAction[] = ['handed-over', 'received'];

/**
 * The buttons under a request. It shows exactly the actions the API listed in
 * "allowedActions" for this user, so nobody sees a button that would fail.
 * After an action the API returns the updated request, which we pass to the parent (changed).
 */
@Component({
  selector: 'app-request-actions',
  imports: [FormsModule, TranslatePipe],
  template: `
    @if (error()) {
      <div class="alert alert-danger py-2 mb-2" role="alert">{{ error() }}</div>
    }

    @if (noteFor(); as action) {
      <!-- Short note before rejecting / cancelling / reporting a problem -->
      <div class="border rounded-3 p-3 bg-light">
        <label class="form-label" [for]="'note-' + request().id">{{ 'actions.note.' + action | t }}</label>
        <textarea class="form-control mb-2" rows="2" maxlength="500" [id]="'note-' + request().id"
                  [(ngModel)]="note" [placeholder]="'actions.notePlaceholder' | t"></textarea>
        <div class="d-flex gap-2">
          <button type="button" class="btn btn-danger flex-fill" [disabled]="working()" (click)="run(action)">
            {{ 'actions.confirm.' + action | t }}
          </button>
          <button type="button" class="btn btn-outline-secondary" [disabled]="working()" (click)="noteFor.set(null)">
            {{ 'common.back' | t }}
          </button>
        </div>
      </div>
    } @else if (actions().length > 0) {
      <div class="d-flex flex-wrap gap-2">
        @for (action of actions(); track $index) {
          <button type="button" class="btn flex-fill" [class]="buttonStyle(action)" [disabled]="working()"
                  (click)="start(action)">
            {{ 'actions.' + action | t }}
          </button>
        }
      </div>
    }
  `,
})
export class RequestActions {
  private requests = inject(RequestService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);

  readonly request = input.required<ResourceRequest>();
  /** Sends the updated request after an action, or null when the list should be reloaded (error). */
  readonly changed = output<ResourceRequest | null>();

  protected readonly working = signal(false);
  protected readonly error = signal('');
  protected readonly noteFor = signal<RequestAction | null>(null);
  protected note = '';

  /** The API's allowed actions, in a fixed order (main action first). */
  protected readonly actions = computed(() =>
    MEMBER_ACTIONS.filter((action) => this.request().allowedActions.includes(action)),
  );

  buttonStyle(action: RequestAction): string {
    if (action === 'approve' || action === 'handed-over' || action === 'received') {
      return 'btn-primary';
    }
    return 'btn-outline-danger';
  }

  start(action: RequestAction): void {
    this.error.set('');
    if (NOTE_ACTIONS.includes(action)) {
      this.note = '';
      this.noteFor.set(action);
      return;
    }
    if (CONFIRM_ACTIONS.includes(action)) {
      const r = this.request();
      const question = this.translation.t('actions.ask.' + action, {
        quantity: r.quantity,
        unit: r.resource.unit,
        title: r.resource.title,
        name: action === 'handed-over' ? r.requester.displayName : r.provider.displayName,
      });
      if (!window.confirm(question)) {
        return;
      }
    }
    this.run(action);
  }

  run(action: RequestAction): void {
    this.working.set(true);
    this.error.set('');
    const note = this.note.trim() || null;

    this.requests.act(this.request().id, action, note).subscribe({
      next: (updated) => {
        this.working.set(false);
        this.noteFor.set(null);
        this.toast.success(this.translation.t('actions.done.' + action));
        this.changed.emit(updated);
      },
      error: (err) => {
        // For example: not enough quantity left, or someone changed the request at the same time.
        // The parent reloads, so the screen shows the latest state with the message above it.
        this.working.set(false);
        this.error.set(errorMessage(err));
        if (err.status === 409) {
          // The request changed meanwhile, so close the note box: the reloaded request
          // brings its own (new) list of allowed buttons.
          this.noteFor.set(null);
          this.changed.emit(null);
        }
      },
    });
  }
}
