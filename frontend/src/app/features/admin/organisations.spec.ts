import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AdminUser } from '../../core/models';
import { AdminOrganisations } from './organisations';

/** An organisation waiting to be checked, as GET /api/admin/users sends it. */
function adminUser(id: string, changes: Partial<AdminUser> = {}): AdminUser {
  return {
    id, fullName: 'Rekha Shah', displayName: 'Helping Hands NGO', phone: '+919876543210', email: 'help@example.org',
    accountType: 'Organisation', organisationName: 'Helping Hands NGO', organisationStatus: 'Pending',
    organisationReviewNote: null, stateName: 'Uttar Pradesh', districtName: 'Lucknow', area: 'Gomti Nagar', pinCode: '226010',
    addressLine: '12 Vibhuti Khand', isAdmin: false, isBlocked: false, blockedReason: null, createdAt: '2026-12-01T10:00:00Z',
    ...changes,
  };
}

function page<T>(items: T[]) {
  return { items, page: 1, pageSize: 50, totalCount: items.length, hasMore: false };
}

describe('AdminOrganisations', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.verify();
  });

  /** Answers the "organisations waiting" call and checks it asked for Pending ones. */
  function answerList(items: AdminUser[]): void {
    const call = http.expectOne((r) => r.url === '/api/admin/users');
    expect(call.request.params.get('organisationStatus')).toBe('Pending');
    call.flush(page(items));
  }

  async function open(items: AdminUser[]) {
    const fixture = TestBed.createComponent(AdminOrganisations);
    fixture.detectChanges();
    answerList(items);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function button(element: HTMLElement, label: string): HTMLButtonElement {
    const found = [...element.querySelectorAll('button')].find((b) => b.textContent!.trim() === label);
    expect(found).toBeTruthy();
    return found!;
  }

  it('shows the organisations waiting with their details', async () => {
    const { element } = await open([adminUser('org-1')]);
    const text = element.textContent!;
    expect(text).toContain('Helping Hands NGO');
    expect(text).toContain('Rekha Shah');
    expect(text).toContain('+91 98765 43210');
    expect(text).toContain('help@example.org');
    expect(text).toContain('12 Vibhuti Khand');
    expect(text).toContain('Lucknow');
  });

  it('shows a message when no organisation is waiting', async () => {
    const { element } = await open([]);
    expect(element.textContent).toContain('No organisations waiting');
  });

  it('shows the error and Try again when the list cannot be loaded', async () => {
    const fixture = TestBed.createComponent(AdminOrganisations);
    fixture.detectChanges();
    http.expectOne((r) => r.url === '/api/admin/users').flush(
      { status: 403, title: 'You are not allowed to do this.' },
      { status: 403, statusText: 'Forbidden' },
    );
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('You are not allowed to do this.');
    button(element, 'Try again').click();
    answerList([]);
  });

  it('approves only after the admin confirms, then loads the list again', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([adminUser('org-1')]);

    button(element, 'Approve').click();
    expect(confirm).toHaveBeenCalled();
    const call = http.expectOne('/api/admin/users/org-1/verify-organisation');
    expect(call.request.method).toBe('POST');
    call.flush(null, { status: 204, statusText: 'No Content' });
    answerList([]);
    fixture.detectChanges();

    expect(element.textContent).toContain('No organisations waiting');
  });

  it('sends nothing when the admin does not confirm', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { element } = await open([adminUser('org-1')]);
    button(element, 'Approve').click();
    http.expectNone('/api/admin/users/org-1/verify-organisation');
  });

  it('rejects with the reason the admin typed, after confirming', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([adminUser('org-1')]);

    button(element, 'Reject').click();
    fixture.detectChanges();
    // The Reject button stays disabled until a reason is written
    expect(button(element, 'Reject').disabled).toBe(true);
    const reason = element.querySelector('textarea')!;
    reason.value = 'Registration number could not be confirmed';
    reason.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    button(element, 'Reject').click();

    const call = http.expectOne('/api/admin/users/org-1/reject-organisation');
    expect(call.request.body).toEqual({ note: 'Registration number could not be confirmed' });
    call.flush(null, { status: 204, statusText: 'No Content' });
    answerList([]);
  });

  it("shows the API's message when an action is refused", async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { fixture, element } = await open([adminUser('org-1')]);

    button(element, 'Approve').click();
    http.expectOne('/api/admin/users/org-1/verify-organisation').flush(
      { status: 400, title: 'This account is not an organisation.' },
      { status: 400, statusText: 'Bad Request' },
    );
    answerList([adminUser('org-1')]);
    fixture.detectChanges();
    expect(element.textContent).toContain('This account is not an organisation.');
  });
});
