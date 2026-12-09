import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { SehatService } from './core/sehat.service';
import { ToastService } from './core/toast.service';
import { TranslatePipe } from './i18n/translation.service';
import { SehatPreview } from './shared/sehat-preview';

/**
 * The app shell: top bar, the current page (router-outlet), pop-up messages,
 * and on phones and tablets a bottom tab bar like in messaging apps.
 */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslatePipe, SehatPreview],
  templateUrl: './app.html',
})
export class App {
  protected auth = inject(AuthService);
  protected toast = inject(ToastService);

  constructor() {
    // Load the featured Sahyog Sehat article once, for the floating preview
    inject(SehatService).loadFeatured();
  }
}
