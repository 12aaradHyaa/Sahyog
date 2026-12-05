import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult, Resource, ResourceSearch, SaveResourceBody } from './models';

/** Calls the listings API (Find Help and Give Help). */
@Injectable({ providedIn: 'root' })
export class ResourceService {
  private http = inject(HttpClient);

  /** Find Help search. Only filters that have a value are sent. */
  search(filters: ResourceSearch): Observable<PagedResult<Resource>> {
    let params = new HttpParams();
    for (const [name, value] of Object.entries(filters)) {
      if (value !== null && value !== undefined && value !== '') {
        params = params.set(name, String(value));
      }
    }
    return this.http.get<PagedResult<Resource>>('/api/resources', { params });
  }

  get(id: number): Observable<Resource> {
    return this.http.get<Resource>(`/api/resources/${id}`);
  }

  mine(): Observable<Resource[]> {
    return this.http.get<Resource[]>('/api/resources/mine');
  }

  create(body: SaveResourceBody): Observable<Resource> {
    return this.http.post<Resource>('/api/resources', body);
  }

  update(id: number, body: SaveResourceBody): Observable<Resource> {
    return this.http.put<Resource>(`/api/resources/${id}`, body);
  }

  /** Close a listing. The API rejects its pending requests. */
  deactivate(id: number): Observable<Resource> {
    return this.http.post<Resource>(`/api/resources/${id}/deactivate`, {});
  }

  activate(id: number): Observable<Resource> {
    return this.http.post<Resource>(`/api/resources/${id}/activate`, {});
  }
}
