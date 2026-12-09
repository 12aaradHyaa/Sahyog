import { Injectable, inject } from '@angular/core';
import { AuthService } from '../../core/auth.service';
import { ResourceSearch } from '../../core/models';

/**
 * Remembers the last Find Help filters while the app is open, so going to an item
 * and pressing Back shows the same search again.
 * The first time, the filters start empty ("Any state", "Any district"), so everyone sees
 * items from every place. The member's profile location is deliberately not used:
 * people often need help from a neighbouring district, and an admin's profile location
 * says nothing about where they want to look.
 */
@Injectable({ providedIn: 'root' })
export class FindHelpFilters {
  private auth = inject(AuthService);

  private saved: ResourceSearch | null = null;
  private savedForUserId: string | null = null;

  get(): ResourceSearch {
    const userId = this.auth.user()?.id ?? null;

    // Start again if nothing is saved yet, or a different person has logged in since.
    if (this.saved === null || this.savedForUserId !== userId) {
      this.saved = {
        search: '',
        categoryId: null,
        stateId: null,
        districtId: null,
        pinCode: '',
      };
      this.savedForUserId = userId;
    }
    return { ...this.saved };
  }

  save(filters: ResourceSearch): void {
    this.saved = { ...filters };
    this.savedForUserId = this.auth.user()?.id ?? null;
  }
}
