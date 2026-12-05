import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { Category, District, State } from './models';

/**
 * States, districts and categories for dropdowns.
 * They rarely change, so each list is downloaded once and then reused (shareReplay).
 */
@Injectable({ providedIn: 'root' })
export class ReferenceDataService {
  private http = inject(HttpClient);

  readonly states$: Observable<State[]> = this.http.get<State[]>('/api/states').pipe(shareReplay(1));
  readonly categories$: Observable<Category[]> = this.http
    .get<Category[]>('/api/categories')
    .pipe(shareReplay(1));

  private districtCache = new Map<number, Observable<District[]>>();

  districts(stateId: number): Observable<District[]> {
    let districts = this.districtCache.get(stateId);
    if (!districts) {
      districts = this.http
        .get<District[]>(`/api/states/${stateId}/districts`)
        .pipe(shareReplay(1));
      this.districtCache.set(stateId, districts);
    }
    return districts;
  }
}
