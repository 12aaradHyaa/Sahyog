import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslatePipe } from '../../i18n/translation.service';

/** The two tabs at the top of Give Help: "My listings" and "Requests for my items". */
@Component({
  selector: 'app-give-tabs',
  imports: [RouterLink, RouterLinkActive, TranslatePipe],
  template: `
    <h1 class="page-title">{{ 'nav.giveHelp' | t }}</h1>
    <ul class="nav nav-pills nav-fill gap-2 my-3">
      <li class="nav-item">
        <a class="nav-link border" routerLink="/give" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">
          <i class="bi bi-box-seam"></i> {{ 'give.tabListings' | t }}
        </a>
      </li>
      <li class="nav-item">
        <a class="nav-link border" routerLink="/give/requests" routerLinkActive="active">
          <i class="bi bi-inbox"></i> {{ 'give.tabRequests' | t }}
        </a>
      </li>
    </ul>
  `,
  styles: `
    .nav-link {
      color: #334155;
      background: #fff;
    }
    .nav-link.active {
      background: var(--sahyog-green);
      border-color: var(--sahyog-green) !important;
    }
  `,
})
export class GiveTabs {}
