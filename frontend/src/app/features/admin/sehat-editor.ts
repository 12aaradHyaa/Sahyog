import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, switchMap, tap } from 'rxjs';
import { errorMessage, fieldErrorMessages } from '../../core/errors';
import { SaveSehatArticleBody, SehatAdminView, SehatArticle, SehatCategory } from '../../core/models';
import { SEHAT_CATEGORIES, SehatService } from '../../core/sehat.service';
import { ToastService } from '../../core/toast.service';
import { TranslatePipe, TranslationService } from '../../i18n/translation.service';
import { FieldError } from '../../shared/field-error';
import { AdminTabs } from './admin-tabs';

/**
 * Admin -> Sahyog Sehat (/admin/sehat). One form that is used in three ways:
 * - writing a new article (saved as a draft, not shown to members),
 * - continuing the saved draft, then "Publish" (it replaces the article everyone sees),
 * - editing the article everyone sees now ("Save changes" shows the change at once).
 * The API checks admin access, the category and the text lengths again.
 */
@Component({
  selector: 'app-admin-sehat-editor',
  imports: [ReactiveFormsModule, DatePipe, TranslatePipe, FieldError, AdminTabs],
  templateUrl: './sehat-editor.html',
})
export class AdminSehatEditor implements OnInit {
  private sehat = inject(SehatService);
  private toast = inject(ToastService);
  private translation = inject(TranslationService);

  protected readonly categories = SEHAT_CATEGORIES;
  protected readonly view = signal<SehatAdminView | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal('');
  protected readonly saving = signal(false);
  protected readonly saveError = signal('');
  protected readonly serverErrors = signal<Record<string, string>>({});

  /** The article in the form: the draft's id, the featured article's id, or null for a new article. */
  protected readonly editingId = signal<number | null>(null);

  /** True when the form holds the article everyone sees now. */
  protected readonly editingFeatured = computed(() => {
    const featured = this.view()?.featured;
    return featured !== null && featured !== undefined && featured.id === this.editingId();
  });

  // Same limits as the API (SaveSehatArticleRequest); the API checks them again.
  protected readonly form = inject(FormBuilder).nonNullable.group({
    category: ['' as SehatCategory | '', Validators.required],
    title: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(150)]],
    content: ['', [Validators.required, Validators.minLength(20), Validators.maxLength(10000)]],
  });

  ngOnInit(): void {
    this.load();
  }

  /** Loads the featured article and the draft. The form starts with the draft, or empty. */
  load(): void {
    this.loading.set(true);
    this.loadError.set('');
    this.sehat.adminView().subscribe({
      next: (view) => {
        this.view.set(view);
        this.fillForm(view.draft);
        this.loading.set(false);
      },
      error: (err) => {
        this.loadError.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }

  /** "Edit this article": put the featured article in the form. */
  editFeatured(): void {
    this.fillForm(this.view()?.featured ?? null);
  }

  /** "Write a new article instead": back to the draft (or an empty form). */
  backToDraft(): void {
    this.fillForm(this.view()?.draft ?? null);
  }

  /** Saves without publishing. Members do not see a draft. */
  saveDraft(): void {
    if (!this.checkForm()) {
      return;
    }
    this.send(this.saveForm(), 'admin.sehat.draftSaved');
  }

  /** Saves, then publishes. The new article replaces the one everyone sees. */
  publish(): void {
    if (!this.checkForm()) {
      return;
    }
    if (!window.confirm(this.translation.t('admin.sehat.confirmPublish'))) {
      return;
    }
    const saveThenPublish = this.saveForm().pipe(
      // Remember the saved draft, so trying again after a failed publish does not create a second one
      tap((saved) => this.editingId.set(saved.id)),
      switchMap((saved) => this.sehat.publish(saved.id)),
    );
    this.send(saveThenPublish, 'admin.sehat.published');
  }

  /** Saves changes to the article everyone sees (shown at once). */
  saveFeatured(): void {
    if (!this.checkForm()) {
      return;
    }
    if (!window.confirm(this.translation.t('admin.sehat.confirmSaveFeatured'))) {
      return;
    }
    this.send(this.saveForm(), 'admin.sehat.featuredSaved');
  }

  // ---- helpers ----

  private fillForm(article: SehatArticle | null): void {
    this.editingId.set(article?.id ?? null);
    this.form.reset({ category: article?.category ?? '', title: article?.title ?? '', content: article?.content ?? '' });
    this.serverErrors.set({});
    this.saveError.set('');
  }

  private checkForm(): boolean {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return false;
    }
    return true;
  }

  /** New article -> POST (create draft); existing draft or featured article -> PUT (update). */
  private saveForm(): Observable<SehatArticle> {
    const value = this.form.getRawValue();
    const body: SaveSehatArticleBody = {
      category: value.category as SehatCategory,
      title: value.title,
      content: value.content,
    };
    const id = this.editingId();
    return id === null ? this.sehat.createDraft(body) : this.sehat.update(id, body);
  }

  /** Runs a save, then shows a message, refreshes the floating preview and reloads the editor. */
  private send(action: Observable<SehatArticle>, doneKey: string): void {
    this.saving.set(true);
    this.saveError.set('');
    this.serverErrors.set({});
    action.subscribe({
      next: () => {
        this.saving.set(false);
        this.toast.success(this.translation.t(doneKey));
        this.sehat.loadFeatured();
        this.load();
      },
      error: (err) => {
        // For example a field the API refused, or the article was replaced meanwhile (409)
        this.saving.set(false);
        this.serverErrors.set(fieldErrorMessages(err));
        this.saveError.set(errorMessage(err));
      },
    });
  }
}
