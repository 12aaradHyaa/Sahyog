import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { filter, map } from 'rxjs';
import { SehatService } from '../core/sehat.service';
import { TranslatePipe } from '../i18n/translation.service';

/**
 * Pages where the floating preview would get in the way: the article itself, admin pages,
 * and pages with important forms (login, register, profile, listing forms).
 */
const HIDDEN_ON = ['/sehat', '/admin', '/login', '/register', '/profile', '/give/new'];

/**
 * The small Sahyog Sehat card in the bottom-right corner. It shows the featured article's
 * category and title and opens the full article. It is not shown when nothing is published,
 * on the pages above, or after the person closes it (until the app is opened again).
 */
@Component({
  selector: 'app-sehat-preview',
  imports: [RouterLink, TranslatePipe],
  template: `
    @if (visible(); as article) {
      <aside class="sehat-preview shadow" [attr.aria-label]="'sehat.name' | t">
        <a routerLink="/sehat" class="d-flex align-items-start gap-2 text-decoration-none text-body flex-grow-1">
          <i class="bi bi-heart-pulse text-primary fs-4"></i>
          <span class="min-w-0">
            <span class="d-block small fw-semibold text-primary">
              {{ 'sehat.name' | t }} · {{ 'sehat.category.' + article.category | t }}
            </span>
            <span class="d-block fw-semibold sehat-preview-title">{{ article.title }}</span>
          </span>
        </a>
        <button type="button" class="btn-close flex-shrink-0" [attr.aria-label]="'sehat.hidePreview' | t"
                (click)="dismissed.set(true)"></button>
      </aside>
    }
  `,
})
export class SehatPreview {
  private sehat = inject(SehatService);
  private router = inject(Router);

  /** True after the person closes the card. */
  protected readonly dismissed = signal(false);

  /** The address of the current page, updated after every navigation. */
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  /** The article to show, or null when the card should be hidden. */
  readonly visible = computed(() => {
    const article = this.sehat.featured();
    if (!article || this.dismissed()) {
      return null;
    }
    const url = this.url();
    const hiddenHere = HIDDEN_ON.some((page) => url.startsWith(page)) || url.endsWith('/edit');
    return hiddenHere ? null : article;
  });
}
