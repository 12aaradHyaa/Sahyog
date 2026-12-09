import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RequestAction, ResourceRequest } from '../../core/models';
import { AdminProblems } from './problems';

/** A request with a reported problem, as the admin API sends it. */
function disputed(allowedActions: RequestAction[] = ['admin-resolve'], withHistory = false): ResourceRequest {
  const person = (displayName: string, phone: string) => ({
    displayName, isOrganisation: false, isVerified: false, districtName: 'Lucknow', area: 'Gomti Nagar', phone, addressLine: null,
  });
  return {
    id: 9, status: 'Disputed', quantity: 2, message: null, createdAt: '2026-12-08T13:00:00Z',
    updatedAt: '2026-12-08T13:01:00Z', handedOverAt: '2026-12-08T13:01:00Z',
    resource: { id: 5, title: 'School uniforms', unit: 'sets', categoryName: 'Clothes', categoryIcon: 'bag', isActive: true },
    provider: person('Meera', '+917196892650'), requester: person('Asha', '+919204002142'),
    viewerRole: 'Admin', allowedActions,
    history: withHistory
      ? [
          { fromStatus: null, toStatus: 'Pending', changedBy: 'Asha', note: null, changedAt: '2026-12-08T13:00:00Z' },
          { fromStatus: 'HandedOver', toStatus: 'Disputed', changedBy: 'Asha', note: 'Nobody came', changedAt: '2026-12-08T13:01:00Z' },
        ]
      : null,
  };
}

function page(items: ResourceRequest[]) {
  return { items, page: 1, pageSize: 50, totalCount: items.length, hasMore: false };
}

describe('AdminProblems', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.verify();
  });

  function answerList(items: ResourceRequest[]): void {
    const call = http.expectOne((r) => r.url === '/api/admin/requests');
    expect(call.request.params.get('needsReview')).toBe('true');
    call.flush(page(items));
  }

  async function open(items: ResourceRequest[]) {
    const fixture = TestBed.createComponent(AdminProblems);
    fixture.detectChanges();
    answerList(items);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function button(element: Element, label: string): HTMLButtonElement {
    const found = [...element.querySelectorAll('button')].find((b) => b.textContent!.trim() === label);
    expect(found).toBeTruthy();
    return found!;
  }

  /** Opens the review of request 9 and answers it with the given request. */
  function review(fixture: { detectChanges(): void }, element: HTMLElement, details: ResourceRequest): void {
    button(element, 'Review').click();
    http.expectOne('/api/requests/9').flush(details);
    fixture.detectChanges();
  }

  function choose(fixture: { detectChanges(): void }, element: HTMLElement, outcomeId: string, reasonText: string): void {
    const radio = element.querySelector('#' + outcomeId) as HTMLInputElement;
    radio.click();
    const reason = element.querySelector('textarea')!;
    reason.value = reasonText;
    reason.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  it('lists the requests that need a decision with both people', async () => {
    const { element } = await open([disputed()]);
    const text = element.textContent!;
    expect(text).toContain('School uniforms');
    expect(text).toContain('Problem reported');
    expect(text).toContain('Asha');
    expect(text).toContain('+91 92040 02142');
    expect(text).toContain('Meera');
  });

  it('shows a message when there is nothing to decide', async () => {
    const { element } = await open([]);
    expect(element.textContent).toContain('Nothing to decide');
  });

  it('shows the history with the reason the receiver gave', async () => {
    const { fixture, element } = await open([disputed()]);
    review(fixture, element, disputed(['admin-resolve'], true));
    expect(element.textContent).toContain('History');
    expect(element.textContent).toContain('"Nobody came"');
    expect(element.textContent).toContain('The item was received');
    expect(element.textContent).toContain('The item was not received');
  });

  it('does not show the decision form when the API does not allow it', async () => {
    const { fixture, element } = await open([disputed()]);
    review(fixture, element, disputed([], true));
    expect(element.textContent).not.toContain('Close this case');
  });

  it('needs an outcome and a reason, asks for confirmation, then resolves and reloads', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([disputed()]);
    review(fixture, element, disputed(['admin-resolve'], true));

    expect(button(element, 'Close this case').disabled).toBe(true);
    choose(fixture, element, 'not-received-9', 'Spoke to both; nothing was given');
    button(element, 'Close this case').click();

    expect(confirm.mock.calls[0][0]).toContain('NOT received');
    const call = http.expectOne('/api/admin/requests/9/resolve');
    expect(call.request.body).toEqual({ itemWasReceived: false, note: 'Spoke to both; nothing was given' });
    call.flush({ ...disputed([]), status: 'ClosedNotReceived' });
    answerList([]);
    fixture.detectChanges();
    expect(element.textContent).toContain('Nothing to decide');
  });

  it('sends nothing when the admin does not confirm', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { fixture, element } = await open([disputed()]);
    review(fixture, element, disputed(['admin-resolve'], true));
    choose(fixture, element, 'received-9', 'Giver showed a photo');
    button(element, 'Close this case').click();
    http.expectNone('/api/admin/requests/9/resolve');
  });

  it("shows the API's message when the case was already closed", async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([disputed()]);
    review(fixture, element, disputed(['admin-resolve'], true));
    choose(fixture, element, 'received-9', 'Giver showed a photo');
    button(element, 'Close this case').click();

    http.expectOne('/api/admin/requests/9/resolve').flush(
      { status: 409, title: 'You cannot close this request because it is now "Completed".' },
      { status: 409, statusText: 'Conflict' },
    );
    answerList([]);
    fixture.detectChanges();
    expect(element.textContent).toContain('You cannot close this request because it is now "Completed".');
  });
});
