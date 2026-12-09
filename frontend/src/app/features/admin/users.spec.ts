import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { AdminUser } from '../../core/models';
import { AdminUsers } from './users';

/** A member account as GET /api/admin/users sends it. */
function adminUser(id: string, changes: Partial<AdminUser> = {}): AdminUser {
  return {
    id, fullName: 'Asha Devi', displayName: 'Asha Devi', phone: '+919204002142', email: null,
    accountType: 'Individual', organisationName: null, organisationStatus: 'NotApplicable',
    organisationReviewNote: null, stateName: 'Uttar Pradesh', districtName: 'Lucknow', area: 'Gomti Nagar', pinCode: '226010',
    addressLine: null, isAdmin: false, isBlocked: false, blockedReason: null, createdAt: '2026-12-01T10:00:00Z',
    ...changes,
  };
}

function page(items: AdminUser[]) {
  return { items, page: 1, pageSize: 20, totalCount: items.length, hasMore: false };
}

describe('AdminUsers', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        // The logged-in admin (to mark their own account)
        { provide: AuthService, useValue: { user: signal({ id: 'admin-1' }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.verify();
  });

  function answerList(items: AdminUser[]) {
    const call = http.expectOne((r) => r.url === '/api/admin/users');
    call.flush(page(items));
    return call.request;
  }

  async function open(items: AdminUser[]) {
    const fixture = TestBed.createComponent(AdminUsers);
    fixture.detectChanges();
    answerList(items);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function cardButtons(card: Element): string[] {
    return [...card.querySelectorAll('button')].map((b) => b.textContent!.trim());
  }

  function button(element: Element, label: string): HTMLButtonElement {
    const found = [...element.querySelectorAll('button')].find((b) => b.textContent!.trim() === label);
    expect(found).toBeTruthy();
    return found!;
  }

  it('shows each account with its status and only the matching button', async () => {
    const { element } = await open([
      adminUser('u-1'),
      adminUser('u-2', { displayName: 'Ravi', isBlocked: true, blockedReason: 'Spam listings' }),
      adminUser('admin-1', { displayName: 'Sahyog Admin', isAdmin: true }),
    ]);
    const cards = element.querySelectorAll('.card');

    expect(cards[0].textContent).toContain('Active');
    expect(cards[0].textContent).toContain('+91 92040 02142');
    expect(cardButtons(cards[0])).toEqual(['Block account']);

    expect(cards[1].textContent).toContain('Blocked');
    expect(cards[1].textContent).toContain('Blocked because: Spam listings');
    expect(cardButtons(cards[1])).toEqual(['Unblock account']);

    // The admin's own account: marked "You", no Block button (the API refuses it too)
    expect(cards[2].textContent).toContain('You');
    expect(cards[2].textContent).toContain('Admin');
    expect(cardButtons(cards[2])).toEqual([]);
  });

  it('searches by the text typed and filters blocked accounts', async () => {
    const { fixture, element } = await open([]);
    expect(element.textContent).toContain('No accounts found');

    const box = element.querySelector('#user-search') as HTMLInputElement;
    box.value = 'Asha';
    box.dispatchEvent(new Event('input'));
    const filter = element.querySelector('#user-filter') as HTMLSelectElement;
    filter.value = 'blocked';
    filter.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    const request = answerList([]);
    expect(request.params.get('search')).toBe('Asha');
    expect(request.params.get('blocked')).toBe('true');
  });

  it('blocks with a reason after confirming, then loads the list again', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([adminUser('u-1')]);

    button(element, 'Block account').click();
    fixture.detectChanges();
    expect(button(element, 'Block account').disabled).toBe(true); // reason still empty
    const reason = element.querySelector('textarea')!;
    reason.value = 'Fake listings';
    reason.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    button(element, 'Block account').click();

    const call = http.expectOne('/api/admin/users/u-1/block');
    expect(call.request.body).toEqual({ note: 'Fake listings' });
    call.flush(null, { status: 204, statusText: 'No Content' });
    answerList([adminUser('u-1', { isBlocked: true, blockedReason: 'Fake listings' })]);
    fixture.detectChanges();
    expect(element.textContent).toContain('Blocked because: Fake listings');
  });

  it('unblocks only after the admin confirms', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const { element } = await open([adminUser('u-2', { isBlocked: true })]);

    button(element, 'Unblock account').click();
    http.expectNone('/api/admin/users/u-2/unblock');

    button(element, 'Unblock account').click();
    expect(confirm).toHaveBeenCalledTimes(2);
    http.expectOne('/api/admin/users/u-2/unblock').flush(null, { status: 204, statusText: 'No Content' });
    answerList([adminUser('u-2')]);
  });

  it("shows the API's message when blocking is refused", async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([adminUser('u-1')]);
    button(element, 'Block account').click();
    fixture.detectChanges();
    const reason = element.querySelector('textarea')!;
    reason.value = 'Test';
    reason.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    button(element, 'Block account').click();

    http.expectOne('/api/admin/users/u-1/block').flush(
      { status: 400, title: 'You cannot block your own account.' },
      { status: 400, statusText: 'Bad Request' },
    );
    answerList([adminUser('u-1')]);
    fixture.detectChanges();
    expect(element.textContent).toContain('You cannot block your own account.');
  });
});
