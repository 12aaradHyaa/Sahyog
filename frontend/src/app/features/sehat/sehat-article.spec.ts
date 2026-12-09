import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SehatArticle } from '../../core/models';
import { SehatArticlePage } from './sehat-article';

const ARTICLE: SehatArticle = {
  id: 3, category: 'HomemadeRecipes', title: 'Moong dal khichdi',
  content: 'Wash the rice and dal.\n\nCook with turmeric and salt.\n<script>alert(1)</script>',
  publishedAt: '2026-12-08T10:00:00Z', updatedAt: '2026-12-08T10:00:00Z', isFeatured: true,
};

describe('SehatArticlePage', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(answer: (call: ReturnType<HttpTestingController['expectOne']>) => void) {
    const fixture = TestBed.createComponent(SehatArticlePage);
    fixture.detectChanges();
    answer(http.expectOne('/api/sehat/current'));
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the title, category, published date, text and the disclaimer', async () => {
    const page = await open((call) => call.flush(ARTICLE));
    expect(page.querySelector('h1')!.textContent).toContain('Moong dal khichdi');
    expect(page.textContent).toContain('Homemade Recipes');
    expect(page.textContent).toContain('Published on 8 December 2026');
    expect(page.textContent).toContain('Cook with turmeric and salt.');
    expect(page.textContent).toContain(
      'This content is for general information only and is not a substitute for professional medical advice.',
    );
    // The text is shown as plain text, never turned into HTML
    expect(page.querySelector('.article-text script')).toBeNull();
    expect(page.querySelector('.article-text')!.textContent).toContain('<script>alert(1)</script>');
  });

  it('shows a friendly message when nothing is published (204)', async () => {
    const page = await open((call) => call.flush(null, { status: 204, statusText: 'No Content' }));
    expect(page.textContent).toContain('No article yet');
    expect(page.querySelector('.article-text')).toBeNull();
  });

  it('shows the error with Try again when the article cannot be loaded', async () => {
    const page = await open((call) => call.flush(null, { status: 0, statusText: 'Unknown Error' }));
    expect(page.textContent).toContain('Cannot reach Sahyog right now');
    expect([...page.querySelectorAll('button')].some((b) => b.textContent!.includes('Try again'))).toBe(true);
  });
});
