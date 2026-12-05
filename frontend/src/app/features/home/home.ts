import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { TranslatePipe } from '../../i18n/translation.service';
import { AccountNotice } from '../../shared/account-notice';

/** Landing page: two big choices, "I need something" and "I want to give". */
@Component({
  selector: 'app-home',
  imports: [RouterLink, TranslatePipe, AccountNotice],
  templateUrl: './home.html',
  styles: `
    .hero {
      background: linear-gradient(135deg, var(--sahyog-green) 0%, #14b8a6 100%);
      color: #fff;
      border-radius: var(--bs-border-radius-lg);
    }
    .choice {
      min-height: 150px;
    }
    .choice i {
      font-size: 2rem;
    }
    .step-number {
      width: 32px;
      height: 32px;
      border-radius: 50%;
      background: var(--sahyog-saffron);
      color: #3b2600;
      font-weight: 700;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
    }
  `,
})
export class Home {
  protected auth = inject(AuthService);
  protected readonly steps = ['home.step1', 'home.step2', 'home.step3', 'home.step4'];
}
