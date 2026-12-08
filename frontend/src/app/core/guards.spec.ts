import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { AuthService } from './auth.service';
import { adminGuard } from './guards';

describe('adminGuard', () => {
  /** Runs the guard for /admin/users as a visitor, a member or an admin. */
  function runGuard(loggedIn: boolean, admin: boolean): boolean | UrlTree {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isLoggedIn: signal(loggedIn), isAdmin: signal(admin) } },
      ],
    });
    const state = { url: '/admin/users' } as RouterStateSnapshot;
    return TestBed.runInInjectionContext(() => adminGuard({} as ActivatedRouteSnapshot, state)) as boolean | UrlTree;
  }

  function address(result: boolean | UrlTree): string {
    return TestBed.inject(Router).serializeUrl(result as UrlTree);
  }

  it('sends visitors to the login page and back afterwards', () => {
    expect(address(runGuard(false, false))).toBe('/login?returnUrl=%2Fadmin%2Fusers');
  });

  it('sends members who are not admins to the home page', () => {
    expect(address(runGuard(true, false))).toBe('/');
  });

  it('lets admins in', () => {
    expect(runGuard(true, true)).toBe(true);
  });
});
