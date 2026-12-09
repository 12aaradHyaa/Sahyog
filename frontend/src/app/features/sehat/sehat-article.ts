import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { errorMessage } from '../../core/errors';
import { SehatArticle } from '../../core/models';
import { SehatService } from '../../core/sehat.service';
import { TranslatePipe } from '../../i18n/translation.service';

/**
 * Sahyog Sehat (/sehat): the one featured article, written by the Sahyog team.
 * Open to everyone. The text is plain text: Angular shows it as text (never as HTML),
 * and the CSS keeps the line breaks the admin typed.
 */
@Component({
  selector: 'app-sehat-article',
  imports: [DatePipe, RouterLink, TranslatePipe],
  templateUrl: './sehat-article.html',
  styles: `
    .article-text {
      white-space: pre-line; /* keep the admin's line breaks and paragraphs */
      font-size: 1.1rem;
      line-height: 1.7;
      max-width: 42rem;
    }
  `,
})
export class SehatArticlePage implements OnInit {
  private sehat = inject(SehatService);

  protected readonly article = signal<SehatArticle | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal('');

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.sehat.current().subscribe({
      next: (article) => {
        this.article.set(article);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }
}
