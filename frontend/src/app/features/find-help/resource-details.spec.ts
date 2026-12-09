import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AuthService } from '../../core/auth.service';
import { Profile, Resource } from '../../core/models';
import { ResourceDetails } from './resource-details';

/** Listing 12 as GET /api/resources/12 sends it. The API leaves phone/address empty when the viewer may not see them. */
function atta(contact: { phone: string | null; addressLine: string | null; contactHidden: boolean }): Resource {
  return {
    id: 12, title: 'Atta (wheat flour), 10 kg bags', description: 'One bag per family please.',
    categoryId: 1, categoryName: 'Food', categoryIcon: 'basket', quantityAvailable: 8, unit: 'bags',
    stateId: 34, stateName: 'Uttar Pradesh', districtId: 715, districtName: 'Lucknow', area: 'Hazratganj', pinCode: '226001',
    isActive: true, deactivationNote: null, createdAt: '2026-12-09T10:00:00Z', updatedAt: '2026-12-09T10:00:00Z',
    isMine: false, contactHidden: contact.contactHidden, pendingRequestCount: null, myOpenRequestId: null, version: '',
    provider: { displayName: 'Test Seva Trust', isOrganisation: true, isVerified: true, phone: contact.phone, addressLine: contact.addressLine },
  };
}

describe('ResourceDetails privacy and asking', () => {
  let http: HttpTestingController;
  const user = signal<Partial<Profile> | null>(null);

  beforeEach(() => {
    user.set(null);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'find/:id', component: ResourceDetails }], withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { user, isLoggedIn: computed(() => user() !== null) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Opens /find/12 and answers the API call with the given listing. */
  async function open(listing: Resource): Promise<HTMLElement> {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/find/12');
    http.expectOne('/api/resources/12').flush(listing);
    harness.detectChanges();
    await harness.fixture.whenStable();
    harness.detectChanges();
    return harness.routeNativeElement!;
  }

  function links(element: HTMLElement): string[] {
    return [...element.querySelectorAll('a')].map((a) => a.getAttribute('href') ?? '');
  }

  it('shows a visitor the public details, no contact links, and login/join links that come back here', async () => {
    const element = await open(atta({ phone: null, addressLine: null, contactHidden: true }));
    const text = element.textContent!;

    expect(text).toContain('Atta (wheat flour), 10 kg bags');
    expect(text).toContain('Hazratganj');
    expect(text).toContain('226001');
    expect(text).toContain('Verified');
    expect(text).toContain('Log in to see the phone number.');
    expect(links(element).some((href) => href.startsWith('tel:') || href.includes('wa.me'))).toBe(false);
    // No request form for visitors: they are asked to log in or join instead
    expect(element.querySelector('form')).toBeNull();
    expect(links(element)).toContain('/login?returnUrl=%2Ffind%2F12');
    expect(links(element)).toContain('/register?returnUrl=%2Ffind%2F12');
  });

  it('shows a member the Call and WhatsApp buttons and the address the API sent', async () => {
    user.set({ id: 'm1', canParticipate: true });
    const element = await open(atta({ phone: '+919876543210', addressLine: '14 Ashok Marg, Hazratganj', contactHidden: false }));

    expect(links(element)).toContain('tel:+919876543210');
    expect(links(element)).toContain('https://wa.me/919876543210');
    expect(element.textContent).toContain('14 Ashok Marg, Hazratganj');
    expect(element.querySelector('form')).not.toBeNull(); // the "Ask for this item" form
  });

  it('tells a logged-in organisation that is waiting for verification why contacts are hidden', async () => {
    user.set({ id: 'o1', canParticipate: false, accountType: 'Organisation', organisationStatus: 'Pending' });
    const element = await open(atta({ phone: null, addressLine: null, contactHidden: true }));
    const text = element.textContent!;

    expect(text).toContain('The phone number is shown once your account can give and ask for items.');
    expect(text).not.toContain('Log in to see the phone number.');
    expect(links(element).some((href) => href.startsWith('tel:') || href.includes('wa.me'))).toBe(false);
    expect(element.querySelector('form')).toBeNull();
  });
});
