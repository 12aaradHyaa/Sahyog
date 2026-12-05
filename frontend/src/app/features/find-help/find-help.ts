import { AsyncPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { Resource, ResourceSearch } from '../../core/models';
import { ReferenceDataService } from '../../core/reference-data.service';
import { ResourceService } from '../../core/resource.service';
import { TranslatePipe } from '../../i18n/translation.service';
import { LocationFields } from '../../shared/location-fields';
import { ResourceCard } from '../../shared/resource-card';
import { FindHelpFilters } from './find-help-filters';

const PAGE_SIZE = 12;

/**
 * Find Help: search listings by words, category, state/district and PIN code.
 * All filtering happens in the API (GET /api/resources); this page only collects the
 * filters and shows the results page by page.
 */
@Component({
  selector: 'app-find-help',
  imports: [ReactiveFormsModule, AsyncPipe, TranslatePipe, LocationFields, ResourceCard],
  templateUrl: './find-help.html',
  styles: `
    .chips {
      display: flex;
      gap: 0.5rem;
      overflow-x: auto;
      padding-bottom: 0.25rem;
      scrollbar-width: none;
    }
    .chips .btn {
      white-space: nowrap;
      border-radius: 999px;
    }
  `,
})
export class FindHelp implements OnInit {
  private resources = inject(ResourceService);
  private savedFilters = inject(FindHelpFilters);
  protected auth = inject(AuthService);
  protected categories$ = inject(ReferenceDataService).categories$;

  protected readonly form = inject(FormBuilder).group({
    search: [''],
    categoryId: [null as number | null],
    stateId: [null as number | null],
    districtId: [null as number | null],
    pinCode: ['', Validators.pattern(/^[0-9]{6}$/)],
  });

  protected readonly results = signal<Resource[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly hasMore = signal(false);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly showFilters = signal(false);
  /** The filters of the search on screen (used for the summary line and "Show more"). */
  protected readonly applied = signal<ResourceSearch>({});
  protected page = 1;

  /** How many of the location filters are in use (shown on the "Filters" button). */
  protected readonly locationFilterCount = computed(() => {
    const f = this.applied();
    return (f.stateId ? 1 : 0) + (f.districtId ? 1 : 0) + (f.pinCode ? 1 : 0);
  });

  /** True while the search is limited to the member's own district (the default). */
  protected readonly isMyDistrict = computed(() => {
    const user = this.auth.user();
    return user !== null && this.applied().districtId === user.districtId;
  });

  ngOnInit(): void {
    const filters = this.savedFilters.get();
    // emitEvent: false so the district is not cleared by the state dropdown logic.
    this.form.patchValue(filters, { emitEvent: false });
    this.runSearch(filters);
  }

  /** "Search" button: read the form and start again from page 1. */
  search(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const filters: ResourceSearch = {
      search: v.search?.trim() ?? '',
      categoryId: v.categoryId,
      stateId: v.stateId,
      districtId: v.districtId,
      pinCode: v.pinCode?.trim() ?? '',
    };
    this.savedFilters.save(filters);
    this.showFilters.set(false);
    this.runSearch(filters);
  }

  /** Category chips search straight away. */
  chooseCategory(categoryId: number | null): void {
    this.form.controls.categoryId.setValue(categoryId);
    this.search();
  }

  /** Used by the "no results" message: drop the location filters and search everywhere. */
  searchEverywhere(): void {
    this.form.patchValue({ stateId: null, districtId: null, pinCode: '' }, { emitEvent: false });
    this.search();
  }

  loadMore(): void {
    this.page++;
    this.load(true);
  }

  retry(): void {
    this.load(this.page > 1);
  }

  private runSearch(filters: ResourceSearch): void {
    this.applied.set(filters);
    this.page = 1;
    this.load(false);
  }

  /** Asks the API for one page. "append" adds it below the results already shown (Show more). */
  private load(append: boolean): void {
    this.loading.set(true);
    this.error.set('');
    this.resources.search({ ...this.applied(), page: this.page, pageSize: PAGE_SIZE }).subscribe({
      next: (result) => {
        this.results.set(append ? [...this.results(), ...result.items] : result.items);
        this.totalCount.set(result.totalCount);
        this.hasMore.set(result.hasMore);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
        if (append) {
          this.page--; // so "Try again" asks for the same page
        }
      },
    });
  }
}
