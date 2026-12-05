import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { ToastService } from './core/toast.service';
import { TranslatePipe } from './i18n/translation.service';

/**
 * The app shell: top bar, the current page (router-outlet), pop-up messages,
 * and on phones a bottom tab bar like in messaging apps.
 */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslatePipe],
  templateUrl: './app.html',
})
export class App {
  protected auth = inject(AuthService);
  protected toast = inject(ToastService);
}
