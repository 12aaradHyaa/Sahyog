import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AdminService } from '../../core/admin.service';
import { errorMessage } from '../../core/errors';
import { AdminSummary } from '../../core/models';
import { TranslatePipe } from '../../i18n/translation.service';
import { AdminTabs } from './admin-tabs';

/**
 * Admin home (/admin): cards that lead to the admin jobs, with the number of things
 * waiting where it helps (GET /api/admin/summary).
 */
@Component({
  selector: 'app-admin-home',
  imports: [RouterLink, TranslatePipe, AdminTabs],
  template: `
    <app-admin-tabs />

    @if (error()) {
      <div class="alert alert-danger d-flex flex-wrap align-items-center gap-2" role="alert">
        <span class="me-auto">{{ error() }}</span>
        <button type="button" class="btn btn-sm btn-outline-danger" (click)="load()">{{ 'common.tryAgain' | t }}</button>
      </div>
    }

    <div class="row g-3">
      <div class="col-md-6 col-lg-3">
        <a routerLink="/admin/organisations" class="card h-100 text-decoration-none">
          <div class="card-body p-4">
            <i class="bi bi-building-check fs-2 text-primary"></i>
            <h2 class="h5 fw-bold mt-2">{{ 'admin.tabOrganisations' | t }}</h2>
            <p class="text-secondary mb-2">{{ 'admin.homeOrganisationsText' | t }}</p>
            @if (summary(); as s) {
              <span class="badge rounded-pill" [class]="s.organisationsWaiting > 0 ? 'text-bg-warning' : 'text-bg-light'">
                {{ 'admin.waitingCount' | t: { count: s.organisationsWaiting } }}
              </span>
            }
          </div>
        </a>
      </div>
      <div class="col-md-6 col-lg-3">
        <a routerLink="/admin/users" class="card h-100 text-decoration-none">
          <div class="card-body p-4">
            <i class="bi bi-people fs-2 text-primary"></i>
            <h2 class="h5 fw-bold mt-2">{{ 'admin.tabUsers' | t }}</h2>
            <p class="text-secondary mb-2">{{ 'admin.homeUsersText' | t }}</p>
            @if (summary(); as s) {
              <span class="badge rounded-pill text-bg-light">{{ 'admin.memberCount' | t: { count: s.members } }}</span>
            }
          </div>
        </a>
      </div>
      <div class="col-md-6 col-lg-3">
        <a routerLink="/admin/problems" class="card h-100 text-decoration-none">
          <div class="card-body p-4">
            <i class="bi bi-exclamation-triangle fs-2 text-primary"></i>
            <h2 class="h5 fw-bold mt-2">{{ 'admin.tabProblems' | t }}</h2>
            <p class="text-secondary mb-2">{{ 'admin.homeProblemsText' | t }}</p>
            @if (summary(); as s) {
              <span class="badge rounded-pill" [class]="s.requestsNeedingReview > 0 ? 'text-bg-danger' : 'text-bg-light'">
                {{ 'admin.waitingCount' | t: { count: s.requestsNeedingReview } }}
              </span>
            }
          </div>
        </a>
      </div>
      <div class="col-md-6 col-lg-3">
        <a routerLink="/admin/sehat" class="card h-100 text-decoration-none">
          <div class="card-body p-4">
            <i class="bi bi-heart-pulse fs-2 text-primary"></i>
            <h2 class="h5 fw-bold mt-2">{{ 'sehat.name' | t }}</h2>
            <p class="text-secondary mb-0">{{ 'admin.homeSehatText' | t }}</p>
          </div>
        </a>
      </div>
    </div>
  `,
})
export class AdminHome implements OnInit {
  private admin = inject(AdminService);

  protected readonly summary = signal<AdminSummary | null>(null);
  protected readonly error = signal('');

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.error.set('');
    this.admin.summary().subscribe({
      next: (summary) => this.summary.set(summary),
      error: (err) => this.error.set(errorMessage(err)),
    });
  }
}
