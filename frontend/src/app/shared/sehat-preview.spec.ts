import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { SehatArticle } from '../core/models';
import { SehatService } from '../core/sehat.service';
import { SehatPreview } from './sehat-preview';

@Component({ template: '' })
class EmptyPage {}

const ARTICLE: SehatArticle = {
  id: 3, category: 'WellnessTips', title: 'Five easy ways to drink more water', content: '...',
  publishedAt: '2026-12-08T10:00:00Z', updatedAt: '2026-12-08T10:00:00Z', isFeatured: true,
};

describe('SehatPreview', () => {
  /** Shows the preview on the given page with the given featured article (or none). */
  async function show(url: string, featured: SehatArticle | null) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', component: EmptyPage }]),
        { provide: SehatService, useValue: { featured: () => featured } },
      ],
    });
    await TestBed.inject(Router).navigateByUrl(url);
    const fixture = TestBed.createComponent(SehatPreview);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the category and title and opens the full article', async () => {
    const { element } = await show('/find', ARTICLE);
    expect(element.textContent).toContain('Wellness Tips');
    expect(element.textContent).toContain('Five easy ways to drink more water');
    expect(element.querySelector('a')!.getAttribute('href')).toBe('/sehat');
  });

  it('is not shown when nothing is published', async () => {
    const { element } = await show('/find', null);
    expect(element.querySelector('.sehat-preview')).toBeNull();
  });

  it('is not shown on the article itself, admin pages or forms', async () => {
    for (const url of ['/sehat', '/admin/users', '/login', '/register', '/profile', '/give/new', '/give/4/edit']) {
      TestBed.resetTestingModule();
      const { element } = await show(url, ARTICLE);
      expect(element.querySelector('.sehat-preview'), url).toBeNull();
    }
  });

  it('can be closed', async () => {
    const { fixture, element } = await show('/', ARTICLE);
    (element.querySelector('button.btn-close') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(element.querySelector('.sehat-preview')).toBeNull();
  });
});
