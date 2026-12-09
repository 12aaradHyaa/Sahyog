import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RequestAction, RequestStatus, ResourceRequest } from '../../core/models';
import { MyRequests } from './my-requests';

/** A request as GET /api/requests/mine would send it to the person who asked. */
function myRequest(id: number, status: RequestStatus, allowedActions: RequestAction[]): ResourceRequest {
  const giver = { displayName: 'Meera', isOrganisation: false, isVerified: false, districtName: 'Lucknow', area: 'Gomti Nagar', phone: '9876543210', addressLine: null };
  const me = { ...giver, displayName: 'You' };
  return {
    id, status, quantity: 2, message: null, createdAt: '2026-12-01T10:00:00Z', updatedAt: '2026-12-01T10:00:00Z', handedOverAt: null,
    resource: { id: 1, title: 'Rice', unit: 'bags', categoryName: 'Food', categoryIcon: 'basket', isActive: true },
    provider: giver, requester: me, viewerRole: 'Requester', allowedActions, history: null,
  };
}

function page(items: ResourceRequest[]) {
  return { items, page: 1, pageSize: 20, totalCount: items.length, hasMore: false };
}

describe('MyRequests', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.verify();
  });

  /** Opens the page and answers the first list call with the given requests. */
  async function open(items: ResourceRequest[]) {
    const fixture = TestBed.createComponent(MyRequests);
    fixture.detectChanges();
    const call = http.expectOne((r) => r.url === '/api/requests/mine');
    expect(call.request.params.get('filter')).toBe('Open');
    call.flush(page(items));
    await fixture.whenStable();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, element };
  }

  /** After every action the page asks the API for the current tab again. */
  function answerReload(items: ResourceRequest[], filter = 'Open'): void {
    const call = http.expectOne((r) => r.url === '/api/requests/mine');
    expect(call.request.params.get('filter')).toBe(filter);
    call.flush(page(items));
  }

  function buttonsIn(card: Element): string[] {
    return [...card.querySelectorAll('app-request-actions button')].map((b) => b.textContent!.trim());
  }

  function clickButton(element: Element, label: string): void {
    const button = [...element.querySelectorAll('button')].find((b) => b.textContent!.trim() === label);
    expect(button).toBeTruthy();
    button!.click();
  }

  it('shows a loading message while the requests are on their way', () => {
    const fixture = TestBed.createComponent(MyRequests);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Loading...');
    http.expectOne((r) => r.url === '/api/requests/mine').flush(page([]));
  });

  it("loads the member's requests and shows item, category, quantity, giver and status", async () => {
    const { element } = await open([myRequest(7, 'Pending', ['cancel'])]);
    const text = element.textContent!;
    expect(text).toContain('Rice');
    expect(text).toContain('Food');
    expect(text).toContain('You asked for 2 bags');
    expect(text).toContain('From Meera');
    expect(text).toContain('Asked on 1 Dec 2026');
    expect(text).toContain('Waiting for reply');
  });

  it('shows a friendly message when there are no requests', async () => {
    const { element } = await open([]);
    expect(element.textContent).toContain('No requests here');
    expect(element.querySelector('a[href="/find"]')).toBeTruthy();
  });

  it('shows each status in everyday words with only the buttons the API allows', async () => {
    const { element } = await open([
      myRequest(1, 'Pending', ['cancel']),
      myRequest(2, 'HandedOver', ['received', 'not-received']),
      myRequest(3, 'Completed', []),
      // Even if a status looks like it needs a button, nothing is shown unless the API lists it
      myRequest(4, 'Approved', []),
    ]);
    const cards = element.querySelectorAll('.card');
    expect(cards[0].textContent).toContain('Waiting for reply');
    expect(buttonsIn(cards[0])).toEqual(['Cancel request']);
    expect(cards[1].textContent).toContain('Handed over');
    expect(cards[1].textContent).toContain('Please confirm once you have it');
    expect(buttonsIn(cards[1])).toEqual(['I have received it', 'I did not receive it']);
    expect(cards[2].textContent).toContain('Completed');
    expect(buttonsIn(cards[2])).toEqual([]);
    expect(cards[3].textContent).toContain('Approved');
    expect(buttonsIn(cards[3])).toEqual([]);
  });

  it('cancels a request after the member confirms, and shows the new status', async () => {
    const { fixture, element } = await open([myRequest(7, 'Pending', ['cancel'])]);

    clickButton(element, 'Cancel request'); // opens the "Why are you cancelling?" box
    fixture.detectChanges();
    expect(http.match(() => true).length).toBe(0); // nothing sent before confirming
    clickButton(element, 'Cancel request'); // confirm

    const call = http.expectOne('/api/requests/7/cancel');
    expect(call.request.method).toBe('POST');
    call.flush(myRequest(7, 'Cancelled', []));
    fixture.detectChanges();
    expect(element.textContent).toContain('Cancelled');
    expect(buttonsIn(element.querySelector('.card')!)).toEqual([]);

    // The API no longer lists it as in progress, so it leaves this tab
    answerReload([]);
    fixture.detectChanges();
    expect(element.textContent).toContain('No requests here');
  });

  it('confirms receipt only after the member says yes', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([myRequest(7, 'HandedOver', ['received', 'not-received'])]);

    clickButton(element, 'I have received it');
    expect(confirm).toHaveBeenCalledWith('Confirm you have received 2 bags of "Rice" from Meera?');
    http.expectOne('/api/requests/7/received').flush(myRequest(7, 'Completed', []));
    fixture.detectChanges();
    expect(element.textContent).toContain('Completed');
    answerReload([myRequest(8, 'Approved', [])]);
  });

  it('moves a request from In progress to Finished as soon as receipt is confirmed', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const other = myRequest(8, 'Approved', ['cancel']);
    other.resource = { ...other.resource, title: 'Blankets' };
    const { fixture, element } = await open([myRequest(7, 'HandedOver', ['received', 'not-received']), other]);

    clickButton(element, 'I have received it');
    http.expectOne('/api/requests/7/received').flush(myRequest(7, 'Completed', []));
    // The In progress tab is loaded again: the API no longer includes the completed request
    answerReload([other]);
    fixture.detectChanges();
    expect(element.querySelectorAll('.card').length).toBe(1);
    expect(element.textContent).not.toContain('Rice');
    expect(element.textContent).toContain('Blankets');

    // ...and it is shown under Finished
    clickButton(element, 'Finished');
    answerReload([myRequest(7, 'Completed', [])], 'Closed');
    fixture.detectChanges();
    expect(element.textContent).toContain('Rice');
    expect(element.textContent).toContain('Completed');
  });

  it('does nothing when the member says no to confirming receipt', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { element } = await open([myRequest(7, 'HandedOver', ['received', 'not-received'])]);

    clickButton(element, 'I have received it');
    http.expectNone('/api/requests/7/received');
  });

  it('reports that the item was not received, with the note', async () => {
    const { fixture, element } = await open([myRequest(7, 'HandedOver', ['received', 'not-received'])]);

    clickButton(element, 'I did not receive it');
    fixture.detectChanges();
    const note = element.querySelector('textarea')!;
    note.value = 'Nobody came';
    note.dispatchEvent(new Event('input'));
    clickButton(element, 'Report problem');

    const call = http.expectOne('/api/requests/7/not-received');
    expect(call.request.body).toEqual({ note: 'Nobody came' });
    call.flush(myRequest(7, 'Disputed', []));
    // The API still counts a reported problem as in progress, so it stays on this tab
    answerReload([myRequest(7, 'Disputed', [])]);
    fixture.detectChanges();

    expect(element.textContent).toContain('Problem reported');
  });

  it('shows the API message and reloads when an action is refused', async () => {
    const { fixture, element } = await open([myRequest(7, 'Pending', ['cancel'])]);

    clickButton(element, 'Cancel request');
    fixture.detectChanges();
    clickButton(element, 'Cancel request');
    http.expectOne('/api/requests/7/cancel').flush(
      { status: 409, title: 'You cannot cancel this request because it is now "Given".' },
      { status: 409, statusText: 'Conflict' },
    );
    // The list is loaded again so the screen shows the latest status
    http.expectOne((r) => r.url === '/api/requests/mine').flush(page([myRequest(7, 'HandedOver', ['received', 'not-received'])]));
    fixture.detectChanges();

    expect(element.textContent).toContain('You cannot cancel this request because it is now "Given".');
    expect(buttonsIn(element.querySelector('.card')!)).toEqual(['I have received it', 'I did not receive it']);
  });

  it('shows an error with Try again when the list cannot be loaded', async () => {
    const fixture = TestBed.createComponent(MyRequests);
    fixture.detectChanges();
    http.expectOne((r) => r.url === '/api/requests/mine').flush(null, { status: 0, statusText: 'Unknown Error' });
    await fixture.whenStable();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Cannot reach Sahyog right now');

    clickButton(element, 'Try again');
    http.expectOne((r) => r.url === '/api/requests/mine').flush(page([]));
    fixture.detectChanges();
    expect(element.textContent).toContain('No requests here');
  });

  it('asks the API for finished requests when "Finished" is chosen', async () => {
    const { element } = await open([]);
    clickButton(element, 'Finished');
    const call = http.expectOne((r) => r.url === '/api/requests/mine');
    expect(call.request.params.get('filter')).toBe('Closed');
    call.flush(page([]));
  });
});
