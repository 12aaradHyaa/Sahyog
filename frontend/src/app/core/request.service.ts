import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult, RequestAction, RequestListFilter, ResourceRequest } from './models';

/** Calls the requests API (asking for items and every step after that). */
@Injectable({ providedIn: 'root' })
export class RequestService {
  private http = inject(HttpClient);

  /** Ask for an item. The API checks quantity, duplicates, own item and the 5-pending limit. */
  create(resourceId: number, quantity: number, message: string | null): Observable<ResourceRequest> {
    return this.http.post<ResourceRequest>('/api/requests', { resourceId, quantity, message });
  }

  get(id: number): Observable<ResourceRequest> {
    return this.http.get<ResourceRequest>(`/api/requests/${id}`);
  }

  /** Requests I made (My Requests). */
  mine(filter: RequestListFilter, page: number, pageSize: number): Observable<PagedResult<ResourceRequest>> {
    const params = new HttpParams().set('filter', filter).set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedResult<ResourceRequest>>('/api/requests/mine', { params });
  }

  /** Requests other people made for my listings, optionally for one listing only. */
  incoming(
    filter: RequestListFilter,
    resourceId: number | null,
    page: number,
    pageSize: number,
  ): Observable<PagedResult<ResourceRequest>> {
    let params = new HttpParams().set('filter', filter).set('page', page).set('pageSize', pageSize);
    if (resourceId) {
      params = params.set('resourceId', resourceId);
    }
    return this.http.get<PagedResult<ResourceRequest>>('/api/requests/incoming', { params });
  }

  /**
   * Runs one of the buttons the API offered in "allowedActions",
   * e.g. act(5, 'approve') calls POST /api/requests/5/approve.
   * The API returns the updated request (with the next allowed actions).
   */
  act(id: number, action: RequestAction, note: string | null = null): Observable<ResourceRequest> {
    return this.http.post<ResourceRequest>(`/api/requests/${id}/${action}`, { note });
  }
}
