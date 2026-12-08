import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AdminSummary, AdminUser, PagedResult, ResourceRequest } from './models';

/** What the admin users list can be narrowed down to (all optional). */
export interface AdminUserSearch {
  search?: string;
  /** "Pending" = organisations waiting to be checked. */
  organisationStatus?: 'Pending' | 'Verified' | 'Rejected';
  blocked?: boolean;
  page?: number;
  pageSize?: number;
}

/**
 * Calls the admin API (/api/admin/...). Every one of these endpoints is protected on
 * the server with [Authorize(Roles = "Admin")], so a member who calls them gets 403
 * even if they open an admin page.
 */
@Injectable({ providedIn: 'root' })
export class AdminService {
  private http = inject(HttpClient);

  /** Counts for the admin home screen. */
  summary(): Observable<AdminSummary> {
    return this.http.get<AdminSummary>('/api/admin/summary');
  }

  // ----- Users and organisations -----

  users(search: AdminUserSearch): Observable<PagedResult<AdminUser>> {
    let params = new HttpParams().set('page', search.page ?? 1).set('pageSize', search.pageSize ?? 20);
    if (search.search) {
      params = params.set('search', search.search);
    }
    if (search.organisationStatus) {
      params = params.set('organisationStatus', search.organisationStatus);
    }
    if (search.blocked !== undefined) {
      params = params.set('blocked', search.blocked);
    }
    return this.http.get<PagedResult<AdminUser>>('/api/admin/users', { params });
  }

  verifyOrganisation(userId: string): Observable<void> {
    return this.http.post<void>(`/api/admin/users/${userId}/verify-organisation`, {});
  }

  /** The reason is required by the API and shown to the organisation. */
  rejectOrganisation(userId: string, note: string): Observable<void> {
    return this.http.post<void>(`/api/admin/users/${userId}/reject-organisation`, { note });
  }

  /** The reason is required by the API. A blocked user cannot log in and their listings are hidden. */
  block(userId: string, note: string): Observable<void> {
    return this.http.post<void>(`/api/admin/users/${userId}/block`, { note });
  }

  unblock(userId: string): Observable<void> {
    return this.http.post<void>(`/api/admin/users/${userId}/unblock`, {});
  }

  // ----- Requests that need a decision -----

  /** Requests with a reported problem (Disputed) or no confirmation after 7 days (Unconfirmed). */
  requestsNeedingReview(page: number, pageSize: number): Observable<PagedResult<ResourceRequest>> {
    const params = new HttpParams().set('needsReview', true).set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedResult<ResourceRequest>>('/api/admin/requests', { params });
  }

  /**
   * Closes a reviewed request. itemWasReceived = true -> Completed,
   * false -> Closed - not received. The API requires a reason.
   */
  resolve(requestId: number, itemWasReceived: boolean, note: string): Observable<ResourceRequest> {
    return this.http.post<ResourceRequest>(`/api/admin/requests/${requestId}/resolve`, { itemWasReceived, note });
  }
}
