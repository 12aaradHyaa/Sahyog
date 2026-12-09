import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { AuthResponse, Profile, ProfileFields, RegisterBody } from './models';

// Keys used in the browser's localStorage, so a login survives a page refresh.
const TOKEN_KEY = 'sahyog.token';
const EXPIRES_KEY = 'sahyog.expiresAt';
const USER_KEY = 'sahyog.user';

/**
 * Remembers who is logged in.
 * The API gives us a JWT "entry pass" at login; we keep it in localStorage and
 * the auth interceptor attaches it to every API call.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);
  private router = inject(Router);

  /** The logged-in member, or null for a visitor. Screens read this signal. */
  readonly user = signal<Profile | null>(null);
  readonly isLoggedIn = computed(() => this.user() !== null);
  readonly isAdmin = computed(() => this.user()?.isAdmin === true);

  constructor() {
    this.restoreSession();
  }

  /** The saved token, or null when there is none or it has expired. */
  get token(): string | null {
    const token = localStorage.getItem(TOKEN_KEY);
    const expiresAt = localStorage.getItem(EXPIRES_KEY);
    if (!token || !expiresAt || new Date(expiresAt) <= new Date()) {
      return null;
    }
    return token;
  }

  login(phone: string, password: string): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>('/api/auth/login', { phone, password })
      .pipe(tap((res) => this.saveSession(res)));
  }

  register(body: RegisterBody): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>('/api/auth/register', body)
      .pipe(tap((res) => this.saveSession(res)));
  }

  /** Reloads my profile from the server (picks up verification or blocking done by an admin). */
  refreshProfile(): Observable<Profile> {
    return this.http.get<Profile>('/api/me').pipe(tap((profile) => this.setUser(profile)));
  }

  updateProfile(body: ProfileFields): Observable<Profile> {
    return this.http.put<Profile>('/api/me', body).pipe(tap((profile) => this.setUser(profile)));
  }

  changePassword(currentPassword: string, newPassword: string): Observable<void> {
    return this.http.post<void>('/api/me/change-password', { currentPassword, newPassword });
  }

  /**
   * Forgets the login on this device and goes back to the home page.
   * The server is not told: a JWT cannot be "switched off" there (no token list in Version 1),
   * so a copy of the token would keep working until it expires. Deleting it here is enough for
   * normal use, because the browser no longer has it to send.
   */
  logout(): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(EXPIRES_KEY);
    localStorage.removeItem(USER_KEY);
    this.user.set(null);
    this.router.navigateByUrl('/');
  }

  private saveSession(res: AuthResponse): void {
    localStorage.setItem(TOKEN_KEY, res.token);
    localStorage.setItem(EXPIRES_KEY, res.expiresAt);
    this.setUser(res.user);
  }

  private setUser(profile: Profile): void {
    localStorage.setItem(USER_KEY, JSON.stringify(profile));
    this.user.set(profile);
  }

  /** On page load: show the saved user straight away (no waiting for the server). */
  private restoreSession(): void {
    const saved = localStorage.getItem(USER_KEY);
    if (!this.token || !saved) {
      localStorage.removeItem(TOKEN_KEY);
      localStorage.removeItem(USER_KEY);
      return;
    }
    this.user.set(JSON.parse(saved) as Profile);
  }

  /**
   * Called once when the app starts (see app.config.ts): asks the server for the
   * latest profile. A 401 here (token no longer valid) is handled by the interceptor.
   * This is the only automatic refresh: if an admin verifies an organisation while it has the
   * app open, its screens still show "being checked" until the page is reloaded. The API already
   * allows it to act, because the server always checks the database, not this saved copy.
   */
  refreshOnStartup(): void {
    if (this.isLoggedIn()) {
      this.refreshProfile().subscribe({ error: () => {} });
    }
  }
}
