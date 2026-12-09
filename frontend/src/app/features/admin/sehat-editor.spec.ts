import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SehatAdminView, SehatArticle } from '../../core/models';
import { AdminSehatEditor } from './sehat-editor';

function article(id: number, changes: Partial<SehatArticle> = {}): SehatArticle {
  return {
    id, category: 'WellnessTips', title: 'Drink more water', content: 'Eight glasses a day keeps you fresh and active.',
    publishedAt: null, updatedAt: '2026-12-08T10:00:00Z', isFeatured: false, ...changes,
  };
}

const PUBLISHED = article(1, { title: 'Ragi porridge', category: 'HomemadeRecipes', publishedAt: '2026-12-01T10:00:00Z', isFeatured: true });

describe('AdminSehatEditor', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.verify();
  });

  async function open(view: SehatAdminView) {
    const fixture = TestBed.createComponent(AdminSehatEditor);
    fixture.detectChanges();
    http.expectOne('/api/admin/sehat').flush(view);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function button(element: HTMLElement, label: string): HTMLButtonElement {
    const found = [...element.querySelectorAll('button')].find((b) => b.textContent!.trim().includes(label));
    expect(found, label).toBeTruthy();
    return found!;
  }

  function fill(fixture: { detectChanges(): void }, element: HTMLElement, category: string, title: string, content: string) {
    (element.querySelector('#cat-' + category) as HTMLInputElement).click();
    for (const [selector, value] of [['#sehat-title', title], ['#sehat-content', content]]) {
      const field = element.querySelector(selector) as HTMLInputElement;
      field.value = value;
      field.dispatchEvent(new Event('input'));
    }
    fixture.detectChanges();
  }

  /** After a successful save the editor reloads itself and the floating preview. */
  function answerReloads(view: SehatAdminView, featured: SehatArticle | null) {
    http.expectOne('/api/sehat/current').flush(featured);
    http.expectOne('/api/admin/sehat').flush(view);
  }

  it('shows the current article and an empty form for a new one', async () => {
    const { element } = await open({ featured: PUBLISHED, draft: null });
    expect(element.textContent).toContain('Shown to everyone now');
    expect(element.textContent).toContain('Ragi porridge');
    expect(element.textContent).toContain('Write a new article');
    expect(element.querySelectorAll('input[type=radio]').length).toBe(4);
    expect((element.querySelector('#sehat-title') as HTMLInputElement).value).toBe('');
  });

  it('does not send an incomplete article and shows what is missing', async () => {
    const { fixture, element } = await open({ featured: null, draft: null });
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    button(element, 'Publish').click();
    fixture.detectChanges();
    expect(element.textContent).toContain('Please choose a category.');
    expect(element.textContent).toContain('The title must be 5 to 150 letters long.');
    expect(element.textContent).toContain('The article must be 20 to 10000 letters long.');
    // afterEach checks that no call was sent
  });

  it('publishes a new article after confirming: saves a draft, then publishes it', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open({ featured: PUBLISHED, draft: null });
    fill(fixture, element, 'InspiringStories', 'A village that grows together', 'Neighbours in Satara share one vegetable garden.');
    button(element, 'Publish').click();

    expect(confirm.mock.calls[0][0]).toContain('replace the article everyone sees');
    const create = http.expectOne((r) => r.method === 'POST' && r.url === '/api/admin/sehat');
    expect(create.request.body).toEqual({
      category: 'InspiringStories', title: 'A village that grows together',
      content: 'Neighbours in Satara share one vegetable garden.',
    });
    create.flush(article(5, { category: 'InspiringStories' }));
    http.expectOne('/api/admin/sehat/5/publish').flush(article(5, { isFeatured: true, publishedAt: '2026-12-08T11:00:00Z' }));
    answerReloads({ featured: article(5, { isFeatured: true, publishedAt: '2026-12-08T11:00:00Z' }), draft: null }, null);
  });

  it('sends nothing when the admin does not confirm publishing', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { fixture, element } = await open({ featured: null, draft: null });
    fill(fixture, element, 'WellnessTips', 'Drink more water', 'Eight glasses a day keeps you fresh and active.');
    button(element, 'Publish').click();
  });

  it('continues the saved draft and saves it with PUT', async () => {
    const { element } = await open({ featured: PUBLISHED, draft: article(7) });
    expect(element.textContent).toContain('Your draft (not published yet)');
    expect((element.querySelector('#sehat-title') as HTMLInputElement).value).toBe('Drink more water');

    button(element, 'Save draft').click();
    const save = http.expectOne('/api/admin/sehat/7');
    expect(save.request.method).toBe('PUT');
    save.flush(article(7));
    answerReloads({ featured: PUBLISHED, draft: article(7) }, PUBLISHED);
  });

  it('edits the article everyone sees after confirming', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open({ featured: PUBLISHED, draft: null });
    button(element, 'Edit this article').click();
    fixture.detectChanges();
    expect(element.textContent).toContain('Edit the article everyone sees');
    expect((element.querySelector('#sehat-title') as HTMLInputElement).value).toBe('Ragi porridge');

    button(element, 'Save changes').click();
    expect(confirm.mock.calls[0][0]).toContain('Everyone will see them');
    const save = http.expectOne('/api/admin/sehat/1');
    expect(save.request.method).toBe('PUT');
    save.flush(PUBLISHED);
    answerReloads({ featured: PUBLISHED, draft: null }, PUBLISHED);
  });

  it("shows the API's message under the field it refused", async () => {
    const { fixture, element } = await open({ featured: null, draft: null });
    fill(fixture, element, 'WellnessTips', 'Drink more water', 'Eight glasses a day keeps you fresh and active.');
    button(element, 'Save draft').click();
    http.expectOne('/api/admin/sehat').flush(
      { status: 400, title: 'One or more validation errors occurred.', errors: { Title: ['The title must be 5 to 150 letters long.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();
    expect(element.querySelectorAll('.text-danger').length).toBeGreaterThan(0);
    expect(element.textContent).toContain('The title must be 5 to 150 letters long.');
  });
});
