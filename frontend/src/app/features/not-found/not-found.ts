import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../i18n/translation.service';

/** Shown for any address the app does not know. */
@Component({
  selector: 'app-not-found',
  imports: [RouterLink, TranslatePipe],
  template: `
    <div class="text-center py-5 narrow">
      <i class="bi bi-signpost-split display-4 text-secondary"></i>
      <h1 class="page-title mt-3">{{ 'notFound.title' | t }}</h1>
      <p class="text-secondary">{{ 'notFound.text' | t }}</p>
      <a routerLink="/" class="btn btn-primary">{{ 'notFound.home' | t }}</a>
    </div>
  `,
})
export class NotFound {}
