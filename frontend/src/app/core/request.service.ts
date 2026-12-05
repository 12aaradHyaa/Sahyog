import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ResourceRequest } from './models';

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
}
