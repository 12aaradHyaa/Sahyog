import { Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl } from '@angular/forms';
import { TranslatePipe } from '../i18n/translation.service';

/**
 * The red message under a form field.
 * Shows the server's message for this field if there is one, otherwise our own
 * message once the user has touched the field and it is invalid.
 */
@Component({
  selector: 'app-field-error',
  imports: [TranslatePipe],
  template: `
    @if (server()) {
      <div class="text-danger small mt-1">{{ server() }}</div>
    } @else if (showOwnMessage()) {
      <div class="text-danger small mt-1">{{ message() | t }}</div>
    }
  `,
})
export class FieldError implements OnInit {
  private destroyRef = inject(DestroyRef);

  readonly control = input.required<AbstractControl>();
  /** Translation key of the message to show. */
  readonly message = input.required<string>();
  readonly server = input<string | undefined>(undefined);

  // Angular only redraws this small component when a signal changes,
  // so we copy the control's state into a signal whenever the control changes.
  protected readonly showOwnMessage = signal(false);

  ngOnInit(): void {
    const control = this.control();
    control.events.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.showOwnMessage.set(control.invalid && control.touched);
    });
  }
}
