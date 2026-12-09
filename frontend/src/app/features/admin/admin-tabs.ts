import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslatePipe } from '../../i18n/translation.service';

/** The links at the top of every admin page: Overview, Organisations, Users, Problems, Sahyog Sehat. */
@Component({
  selector: 'app-admin-tabs',
  imports: [RouterLink, RouterLinkActive, TranslatePipe],
  template: `
    <h1 class="page-title">{{ 'admin.title' | t }}</h1>
    <ul class="nav nav-pills nav-fill gap-2 my-3">
      <li class="nav-item">
        <a class="nav-link border" routerLink="/admin" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">
          <i class="bi bi-speedometer2"></i> {{ 'admin.tabOverview' | t }}
        </a>
      </li>
      <li class="nav-item">
        <a class="nav-link border" routerLink="/admin/organisations" routerLinkActive="active">
          <i class="bi bi-building-check"></i> {{ 'admin.tabOrganisations' | t }}
        </a>
      </li>
      <li class="nav-item">
        <a class="nav-link border" routerLink="/admin/users" routerLinkActive="active">
          <i class="bi bi-people"></i> {{ 'admin.tabUsers' | t }}
        </a>
      </li>
      <li class="nav-item">
        <a class="nav-link border" routerLink="/admin/problems" routerLinkActive="active">
          <i class="bi bi-exclamation-triangle"></i> {{ 'admin.tabProblems' | t }}
        </a>
      </li>
      <li class="nav-item">
        <a class="nav-link border" routerLink="/admin/sehat" routerLinkActive="active">
          <i class="bi bi-heart-pulse"></i> {{ 'sehat.name' | t }}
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
export class AdminTabs {}
