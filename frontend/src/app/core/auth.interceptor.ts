import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Runs for every HTTP call the app makes.
 * 1. Adds "Authorization: Bearer <token>" when the user is logged in.
 * 2. If the server answers 401 (token expired or no longer valid), logs the user out.
 *
 * Only 401 logs out. A 403 means "you are logged in, but not allowed" (for example a blocked
 * account, an organisation still waiting, or a member opening an admin page); the screen shows
 * the API's message instead, so the person understands why.
 * The token is only added to our own /api/ addresses, never to other websites.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const token = auth.token;

  if (token && req.url.startsWith('/api/')) {
    req = req.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
  }

  return next(req).pipe(
    catchError((err: unknown) => {
      if (token && err instanceof HttpErrorResponse && err.status === 401) {
        auth.logout();
      }
      return throwError(() => err);
    }),
  );
};
