import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ResourceRequest } from '../../core/models';
import { RequestDetails } from './request-details';

/** An approved request as GET /api/requests/{id} sends it to the person who asked. */
function approvedRequest(): ResourceRequest {
  const giver = { displayName: 'Meera', isOrganisation: true, isVerified: true, districtName: 'Lucknow', area: 'Gomti Nagar', phone: '9876543210', addressLine: '12 Vibhuti Khand' };
  return {
    id: 7, status: 'Approved', quantity: 2, message: 'For my children', createdAt: '2026-12-01T10:00:00Z',
    updatedAt: '2026-12-02T10:00:00Z', handedOverAt: null,
    resource: { id: 1, title: 'Rice', unit: 'bags', categoryName: 'Food', categoryIcon: 'basket', isActive: true },
    provider: giver, requester: { ...giver, displayName: 'Asha', isOrganisation: false, isVerified: false },
    viewerRole: 'Requester', allowedActions: ['cancel'],
    history: [
      { fromStatus: null, toStatus: 'Pending', changedBy: 'You', note: 'For my children', changedAt: '2026-12-01T10:00:00Z' },
      { fromStatus: 'Pending', toStatus: 'Approved', changedBy: 'Meera', note: null, changedAt: '2026-12-02T10:00:00Z' },
    ],
  };
}

describe('RequestDetails', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(id: number) {
    const fixture = TestBed.createComponent(RequestDetails);
    fixture.componentRef.setInput('id', id);
    fixture.detectChanges();
    return fixture;
  }

  it("shows the request, the giver's contact, the history and the allowed buttons", async () => {
    const fixture = await open(7);
    http.expectOne('/api/requests/7').flush(approvedRequest());
    await fixture.whenStable();
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent!;
    expect(text).toContain('Rice');
    expect(text).toContain('You asked for 2 bags');
    expect(text).toContain('Meera');
    expect(text).toContain('Verified');
    expect(text).toContain('12 Vibhuti Khand');
    expect(text).toContain('Call or message them');
    expect(text).toContain('History');
    expect(text).toContain('Waiting for reply'); // first history step
    const buttons = [...(fixture.nativeElement as HTMLElement).querySelectorAll('app-request-actions button')];
    expect(buttons.map((b) => b.textContent!.trim())).toEqual(['Cancel request']);
  });

  it("shows the API's message for someone else's request and nothing of its contents", async () => {
    const fixture = await open(99);
    // The API answers 404 when the request belongs to another member
    http.expectOne('/api/requests/99').flush(
      { status: 404, title: 'This request could not be found.' },
      { status: 404, statusText: 'Not Found' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('This request could not be found.');
    expect(element.querySelector('app-request-actions')).toBeNull();
  });
});
