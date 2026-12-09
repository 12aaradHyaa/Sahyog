import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RequestAction, ResourceRequest } from '../core/models';
import { RequestActions } from './request-actions';

/** A request as the API would send it, with the given allowed actions. */
function request(allowedActions: RequestAction[]): ResourceRequest {
  const person = { displayName: 'Asha', isOrganisation: false, isVerified: false, districtName: 'Lucknow', area: 'Gomti Nagar', phone: null, addressLine: null };
  return {
    id: 7, status: 'Pending', quantity: 2, message: null, createdAt: '', updatedAt: '', handedOverAt: null,
    resource: { id: 1, title: 'Rice', unit: 'bags', categoryName: 'Food', categoryIcon: 'basket', isActive: true },
    provider: person, requester: person, viewerRole: 'Provider', allowedActions, history: null,
  };
}

describe('RequestActions', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  });

  async function render(allowed: RequestAction[]) {
    const fixture = TestBed.createComponent(RequestActions);
    fixture.componentRef.setInput('request', request(allowed));
    await fixture.whenStable();
    const buttons = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')];
    return { fixture, labels: buttons.map((b) => b.textContent!.trim()), buttons };
  }

  it('shows exactly the buttons the API allows', async () => {
    expect((await render(['approve', 'reject'])).labels).toEqual(['Approve', 'Decline']);
    expect((await render(['handed-over', 'cancel'])).labels).toEqual(['I have given it', 'Cancel request']);
    expect((await render([])).labels).toEqual([]);
  });

  it('never shows admin actions here', async () => {
    expect((await render(['admin-cancel', 'admin-resolve'])).labels).toEqual([]);
  });

  it('calls the matching API endpoint and passes on the updated request', async () => {
    const { fixture, buttons } = await render(['approve']);
    const http = TestBed.inject(HttpTestingController);
    let updated: ResourceRequest | null = null;
    fixture.componentInstance.changed.subscribe((r) => (updated = r));

    buttons[0].click();
    const call = http.expectOne('/api/requests/7/approve');
    expect(call.request.method).toBe('POST');
    call.flush({ ...request(['handed-over', 'cancel']), status: 'Approved' });

    expect(updated!.status).toBe('Approved');
    http.verify();
  });
});
