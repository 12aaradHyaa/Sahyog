import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { SaveSehatArticleBody, SehatAdminView, SehatArticle, SehatCategory } from './models';

/** The four categories, in the order the admin form shows them. */
export const SEHAT_CATEGORIES: SehatCategory[] = ['HomemadeRecipes', 'HealthFactsAndNews', 'InspiringStories', 'WellnessTips'];

/**
 * Calls the Sahyog Sehat API and remembers the featured article for the floating preview.
 * Reading is open to everyone; writing is admin-only and checked by the API (403 otherwise).
 */
@Injectable({ providedIn: 'root' })
export class SehatService {
  private http = inject(HttpClient);

  /** The featured article shown in the floating preview, or null (nothing published, or not loaded). */
  readonly featured = signal<SehatArticle | null>(null);

  /** The featured article. The API answers 204 (empty) when nothing is published, which arrives here as null. */
  current(): Observable<SehatArticle | null> {
    return this.http.get<SehatArticle | null>('/api/sehat/current');
  }

  /**
   * Loads the featured article for the floating preview. Called when the app starts and after an
   * admin publishes or edits. If it fails, the preview simply stays hidden.
   */
  loadFeatured(): void {
    this.current().subscribe({
      next: (article) => this.featured.set(article),
      error: () => this.featured.set(null),
    });
  }

  // ----- Admin -----

  adminView(): Observable<SehatAdminView> {
    return this.http.get<SehatAdminView>('/api/admin/sehat');
  }

  /** Saves a new draft (members do not see it until it is published). */
  createDraft(body: SaveSehatArticleBody): Observable<SehatArticle> {
    return this.http.post<SehatArticle>('/api/admin/sehat', body);
  }

  /** Changes the draft, or the featured article (members see the change at once). */
  update(id: number, body: SaveSehatArticleBody): Observable<SehatArticle> {
    return this.http.put<SehatArticle>(`/api/admin/sehat/${id}`, body);
  }

  /** Makes a draft the featured article; the previous one stops being shown. */
  publish(id: number): Observable<SehatArticle> {
    return this.http.post<SehatArticle>(`/api/admin/sehat/${id}/publish`, {});
  }
}
