import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AdminHome } from './admin-home';

describe('AdminHome', () => {
  it('shows the admin sections (with the numbers waiting) and Sahyog Sehat', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(AdminHome);
    fixture.detectChanges();

    http.expectOne('/api/admin/summary').flush({
      organisationsWaiting: 2, requestsNeedingReview: 1, openRequests: 5, activeListings: 7, members: 12, completedRequests: 3,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const element = fixture.nativeElement as HTMLElement;
    const cards = [...element.querySelectorAll('a.card')];
    expect(cards.map((c) => c.getAttribute('href'))).toEqual(['/admin/organisations', '/admin/users', '/admin/problems', '/admin/sehat']);
    expect(cards[0].textContent).toContain('2 waiting');
    expect(cards[1].textContent).toContain('12 accounts');
    expect(cards[2].textContent).toContain('1 waiting');
    http.verify();
  });
});
