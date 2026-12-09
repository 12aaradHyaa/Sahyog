import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../core/auth.service';
import { Profile } from '../../core/models';
import { FindHelpFilters } from './find-help-filters';

describe('FindHelpFilters', () => {
  const user = signal<Partial<Profile> | null>(null);

  beforeEach(() => {
    user.set(null);
    TestBed.configureTestingModule({ providers: [{ provide: AuthService, useValue: { user } }] });
  });

  it('starts with no location for a visitor', () => {
    const filters = TestBed.inject(FindHelpFilters).get();
    expect(filters.stateId).toBeNull();
    expect(filters.districtId).toBeNull();
  });

  it("does not start with the logged-in member's own state and district", () => {
    user.set({ id: 'u1', stateId: 34, districtId: 715 });
    const filters = TestBed.inject(FindHelpFilters).get();
    expect(filters.stateId).toBeNull();
    expect(filters.districtId).toBeNull();
  });

  it('remembers the last search, but starts again for a different member', () => {
    user.set({ id: 'u1', stateId: 34, districtId: 715 });
    const service = TestBed.inject(FindHelpFilters);
    service.save({ search: 'rice', categoryId: 1, stateId: null, districtId: null, pinCode: '' });
    expect(service.get().search).toBe('rice');

    user.set({ id: 'u2', stateId: 34, districtId: 715 });
    expect(service.get().search).toBe('');
    expect(service.get().districtId).toBeNull();
  });
});
