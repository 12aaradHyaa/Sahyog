import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { Profile, Resource } from '../../core/models';
import { FindHelp } from './find-help';

const MAHARASHTRA = 21;
const UTTAR_PRADESH = 34;
const LUCKNOW = 715;

/** A listing as GET /api/resources would send it (only the fields the card shows matter). */
function listing(id: number, title: string, stateName: string, districtName: string, pinCode: string): Resource {
  return {
    id, title, description: '', categoryId: 1, categoryName: 'Food', categoryIcon: 'basket',
    quantityAvailable: 3, unit: 'bags', stateId: 0, stateName, districtId: 0, districtName,
    area: '', pinCode, isActive: true, deactivationNote: null, createdAt: '2026-12-01T10:00:00Z',
    updatedAt: '2026-12-01T10:00:00Z', isMine: false, contactHidden: false, pendingRequestCount: null,
    myOpenRequestId: null, version: '',
    provider: { displayName: 'Meera', isOrganisation: false, isVerified: false, phone: null, addressLine: null },
  };
}

function page(items: Resource[]) {
  return { items, page: 1, pageSize: 12, totalCount: items.length, hasMore: false };
}

const lucknowRice = listing(1, 'Rice, 5 kg bags', 'Uttar Pradesh', 'Lucknow', '226024');
const mumbaiUniforms = listing(2, 'School uniforms', 'Maharashtra', 'Mumbai City', '400069');

describe('FindHelp', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<FindHelp>;
  let element: HTMLElement;
  const user = signal<Partial<Profile> | null>(null);

  beforeEach(() => {
    user.set(null);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { user } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function render(): Promise<void> {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  /** Answers the next Find Help search and returns it, so the test can check the query. */
  async function answerSearch(items: Resource[]): Promise<TestRequest> {
    const call = http.expectOne((r) => r.url === '/api/resources');
    call.flush(page(items));
    await render();
    return call;
  }

  function params(call: TestRequest): Record<string, string> {
    const p = call.request.params;
    return Object.fromEntries(p.keys().map((k) => [k, p.get(k)!]));
  }

  async function clickButton(label: string): Promise<void> {
    const button = [...element.querySelectorAll('button')].find((b) => b.textContent!.trim().startsWith(label));
    expect(button, `button "${label}"`).toBeTruthy();
    button!.click();
    await render();
  }

  function select(id: string): HTMLSelectElement {
    return element.querySelector(`#${id}`) as HTMLSelectElement;
  }

  function selectedText(id: string): string {
    const s = select(id);
    return s.options[s.selectedIndex].textContent!.trim();
  }

  async function choose(id: string, optionText: string): Promise<void> {
    const s = select(id);
    s.selectedIndex = [...s.options].findIndex((o) => o.textContent!.trim() === optionText);
    s.dispatchEvent(new Event('change'));
    await render();
  }

  async function type(selector: string, value: string): Promise<void> {
    const input = element.querySelector(selector) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await render();
  }

  function pinBox(): HTMLInputElement {
    return element.querySelector('#filterPin') as HTMLInputElement;
  }

  function shownTitles(): string {
    return [...element.querySelectorAll('app-resource-card')].map((c) => c.textContent!).join(' | ');
  }

  /** Opens the page, answers the first search with listings from two states, and opens the location panel. */
  async function open(): Promise<TestRequest> {
    fixture = TestBed.createComponent(FindHelp);
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne('/api/categories').flush([{ id: 1, name: 'Food', icon: 'basket' }]);
    const first = await answerSearch([lucknowRice, mumbaiUniforms]);

    await clickButton('PIN code or area');
    http.expectOne('/api/states').flush([
      { id: MAHARASHTRA, name: 'Maharashtra' },
      { id: UTTAR_PRADESH, name: 'Uttar Pradesh' },
    ]);
    await render();
    return first;
  }

  /** Chooses Uttar Pradesh, then Lucknow. The district list is downloaded the first time only (cached after). */
  async function chooseLucknow(): Promise<void> {
    await choose('filter-state', 'Uttar Pradesh');
    http.match(`/api/states/${UTTAR_PRADESH}/districts`).forEach((call) => call.flush([{ id: LUCKNOW, name: 'Lucknow' }]));
    await render();
    await choose('filter-district', 'Lucknow');
  }

  // ---------- Default ----------

  it('shows listings from every location to a visitor, with no location sent to the API', async () => {
    const first = await open();

    expect(params(first)).toEqual({ page: '1', pageSize: '12' });
    expect(element.querySelector('h1')!.textContent).toContain('Find help near you');
    expect(element.textContent).toContain('Showing items from all locations');
    expect(shownTitles()).toContain('Rice, 5 kg bags');
    expect(shownTitles()).toContain('School uniforms');
  });

  it("does not use a logged-in member's profile location as a filter", async () => {
    // The member's profile is in Andaman and Nicobar Islands (state 1, district 5).
    user.set({ id: 'u1', stateId: 1, districtId: 5, districtName: 'Nicobar', pinCode: '744301' });
    const first = await open();

    expect(params(first)).toEqual({ page: '1', pageSize: '12' });
    expect(selectedText('filter-state')).toBe('Any state');
    expect(selectedText('filter-district')).toBe('Any district');
    expect(pinBox().value).toBe('');
  });

  // ---------- PIN code ----------

  it('searches by exact PIN code only', async () => {
    await open();
    await type('#filterPin', '226024');
    await clickButton('Search PIN');
    const call = await answerSearch([lucknowRice]);

    // Only the PIN is sent: no state or district
    expect(params(call)).toEqual({ pinCode: '226024', page: '1', pageSize: '12' });
    expect(element.textContent).toContain('Showing items with PIN code 226024');
    expect(shownTitles()).toContain('Rice, 5 kg bags');
  });

  it('shows a helpful message when nothing has that PIN code', async () => {
    await open();
    await type('#filterPin', '226011');
    await clickButton('Search PIN');
    await answerSearch([]);

    expect(element.textContent).toContain('Nothing listed with PIN code 226011 right now');
    expect(element.textContent).toContain('PIN search only shows items with exactly this PIN code');
    // "Browse all locations" brings back every place
    await clickButton('Browse all locations');
    const all = await answerSearch([lucknowRice, mumbaiUniforms]);
    expect(params(all)).toEqual({ page: '1', pageSize: '12' });
  });

  it('refuses an empty, short or invalid PIN code without searching', async () => {
    await open();
    for (const bad of ['', '2260', '026024', '22 024']) {
      await type('#filterPin', bad);
      await clickButton('Search PIN');
      expect(element.textContent).toContain('Please enter a valid 6-digit PIN code');
    }
    // No search was sent (checked by http.verify() after the test)
  });

  // ---------- State and district ----------

  it('filters by state, then by district, and shows the place in use', async () => {
    await open();
    await choose('filter-state', 'Uttar Pradesh');
    http.expectOne(`/api/states/${UTTAR_PRADESH}/districts`).flush([{ id: LUCKNOW, name: 'Lucknow' }]);
    await clickButton('Show items in this area');
    const byState = await answerSearch([lucknowRice]);
    expect(params(byState)).toEqual({ stateId: String(UTTAR_PRADESH), page: '1', pageSize: '12' });
    expect(element.textContent).toContain('Showing items in Uttar Pradesh');

    await clickButton('PIN code or area');
    await choose('filter-district', 'Lucknow');
    await clickButton('Show items in this area');
    const byDistrict = await answerSearch([lucknowRice]);
    expect(params(byDistrict)).toEqual({ stateId: String(UTTAR_PRADESH), districtId: String(LUCKNOW), page: '1', pageSize: '12' });
    expect(element.textContent).toContain('Showing items in Lucknow, Uttar Pradesh');
    expect(shownTitles()).not.toContain('School uniforms');
  });

  it('clears the district when the state changes', async () => {
    await open();
    await chooseLucknow();
    expect(selectedText('filter-district')).toBe('Lucknow');

    await choose('filter-state', 'Maharashtra');
    http.expectOne(`/api/states/${MAHARASHTRA}/districts`).flush([{ id: 408, name: 'Mumbai City' }]);
    await render();
    expect(selectedText('filter-district')).toBe('Any district');
  });

  // ---------- Switching between the two ways ----------

  it('keeps only one location method: a PIN clears the area, an area clears the PIN', async () => {
    await open();

    // Typing a PIN after choosing an area clears the state and district
    await chooseLucknow();
    await type('#filterPin', '226016');
    expect(selectedText('filter-state')).toBe('Any state');
    expect(selectedText('filter-district')).toBe('Any district');
    await clickButton('Search PIN');
    const byPin = await answerSearch([]);
    expect(params(byPin)).toEqual({ pinCode: '226016', page: '1', pageSize: '12' });

    // Choosing a state after a PIN clears the PIN
    await clickButton('PIN code or area');
    expect(pinBox().value).toBe('226016');
    await chooseLucknow();
    expect(pinBox().value).toBe('');
    await clickButton('Show items in this area');
    const byArea = await answerSearch([lucknowRice]);
    expect(params(byArea)).toEqual({ stateId: String(UTTAR_PRADESH), districtId: String(LUCKNOW), page: '1', pageSize: '12' });
  });

  // ---------- Words and category ----------

  it('keeps the words and category with a location, and Browse all locations keeps them too', async () => {
    await open();
    await type('input[type=search]', 'rice');
    await type('#filterPin', '226024');
    await clickButton('Search PIN');
    expect(params(await answerSearch([lucknowRice]))).toEqual({ search: 'rice', pinCode: '226024', page: '1', pageSize: '12' });

    await clickButton('Food');
    expect(params(await answerSearch([lucknowRice]))).toEqual({
      search: 'rice', categoryId: '1', pinCode: '226024', page: '1', pageSize: '12',
    });

    await clickButton('Browse all locations');
    expect(params(await answerSearch([lucknowRice]))).toEqual({ search: 'rice', categoryId: '1', page: '1', pageSize: '12' });
    expect(element.textContent).toContain('Showing items from all locations');
  });
});
