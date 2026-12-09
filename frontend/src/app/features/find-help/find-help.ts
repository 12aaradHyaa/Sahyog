import { AsyncPipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { combineLatest, of, take } from 'rxjs';
import { errorMessage } from '../../core/errors';
import { Resource, ResourceSearch } from '../../core/models';
import { ReferenceDataService } from '../../core/reference-data.service';
import { ResourceService } from '../../core/resource.service';
import { TranslatePipe } from '../../i18n/translation.service';
import { PIN_CODE_PATTERN } from '../../shared/address-fields';
import { LocationFields } from '../../shared/location-fields';
import { ResourceCard } from '../../shared/resource-card';
import { FindHelpFilters } from './find-help-filters';

const PAGE_SIZE = 12;

/**
 * Find Help: search listings by words, category, and a place.
 * A place is chosen in ONE of two ways: an exact PIN code, or a state/district.
 * Filling in one clears the other, so they are never mixed. With no place, every location
 * is shown (the user's own profile location is never used as a filter).
 * All filtering happens in the API (GET /api/resources), on each listing's own location;
 * this page only collects the filters and shows the results page by page.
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
  private referenceData = inject(ReferenceDataService);
  private destroyRef = inject(DestroyRef);
  protected categories$ = this.referenceData.categories$;

  protected readonly form = inject(FormBuilder).group({
    search: [''],
    categoryId: [null as number | null],
    stateId: [null as number | null],
    districtId: [null as number | null],
    pinCode: ['', Validators.pattern(PIN_CODE_PATTERN)],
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

  /** Name of the state/district in use, e.g. "Lucknow, Uttar Pradesh" (empty when none). */
  protected readonly areaName = signal('');

  ngOnInit(): void {
    const filters = this.savedFilters.get();
    // emitEvent: false so the district is not cleared by the state dropdown logic.
    this.form.patchValue(filters, { emitEvent: false });
    this.keepOneLocationMethod();
    this.runSearch(filters);
  }

  /**
   * PIN search and state/district search are two separate ways to choose a place.
   * Typing a PIN clears the state and district; choosing a state or district clears the PIN.
   * (Changing the state also clears the district: that is done by LocationFields.)
   */
  private keepOneLocationMethod(): void {
    const { pinCode, stateId, districtId } = this.form.controls;
    pinCode.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((pin) => {
      if (pin && (stateId.value || districtId.value)) {
        this.form.patchValue({ stateId: null, districtId: null });
      }
    });
    for (const control of [stateId, districtId]) {
      control.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((id) => {
        if (id && pinCode.value) {
          pinCode.setValue('');
        }
      });
    }
  }

  /** "Search PIN" button (or Enter in the PIN box): a PIN is required here. */
  searchByPin(): void {
    const pin = this.form.controls.pinCode;
    pin.setValue((pin.value ?? '').trim(), { emitEvent: false });
    if (!pin.value) {
      pin.setErrors({ required: true });
    }
    if (pin.invalid) {
      pin.markAsTouched();
      return;
    }
    this.search();
  }

  /** "Search" button: read the form and start again from page 1. */
  search(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.showFilters.set(true); // the only field that can be invalid is the PIN, inside the panel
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

  /** "Browse all locations": drop the PIN, state and district, keep the words and category. */
  browseAllLocations(): void {
    this.form.patchValue({ stateId: null, districtId: null, pinCode: '' });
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
    this.showAreaName(filters);
    this.page = 1;
    this.load(false);
  }

  /** Looks up the names of the chosen state and district (both lists are cached after the first time). */
  private showAreaName(filters: ResourceSearch): void {
    this.areaName.set('');
    const stateId = filters.stateId;
    if (!stateId) {
      return;
    }
    const districts$ = filters.districtId ? this.referenceData.districts(stateId) : of([]);
    combineLatest([this.referenceData.states$, districts$])
      .pipe(take(1))
      .subscribe(([states, districts]) => {
        const state = states.find((s) => s.id === stateId)?.name ?? '';
        const district = districts.find((d) => d.id === filters.districtId)?.name;
        this.areaName.set(district ? `${district}, ${state}` : state);
      });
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
