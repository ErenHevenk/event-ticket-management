import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';

import { ReactiveFormsModule, FormControl } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PagedResult } from '../../../core/api/paged-result';
import { TranslationService } from '../../../core/i18n/translation.service';
import { CategoriesApiService } from '../../categories/categories-api.service';
import {
  Category,
  categoryLabel,
  eventCategoryLabel,
} from '../../categories/categories.models';
import { CitiesApiService } from '../../cities/cities-api.service';
import { City } from '../../cities/cities.models';
import { VenuesApiService } from '../../venues/venues-api.service';
import { EventsApiService } from '../events-api.service';
import { EventListItem, eventPriceLabel } from '../events.models';
import { EventStatusBadge } from '../event-status-badge/event-status-badge';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';

/**
 * The public event list: search, category filter, paging.
 *
 * It never filters drafts itself. The API excludes them in the query, which is what makes
 * rule 1 a guarantee rather than something a screen could forget.
 */
@Component({
  selector: 'app-event-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LocalisedDatePipe, ReactiveFormsModule, RouterLink, EventStatusBadge],
  templateUrl: './event-list.html',
  styleUrl: './event-list.scss',
})
export class EventList {
  private readonly api = inject(EventsApiService);
  private readonly categoriesApi = inject(CategoriesApiService);
  private readonly venuesApi = inject(VenuesApiService);
  private readonly citiesApi = inject(CitiesApiService);
  private readonly route = inject(ActivatedRoute);
  protected readonly i18n = inject(TranslationService);

  // load() is also called from a click handler, which is not an injection context, so the
  // teardown reference has to be held rather than resolved on the spot.
  private readonly destroyRef = inject(DestroyRef);

  // The header's search box and its category/city pickers land here as query params, so a
  // search started from anywhere in the app opens on this list already filtered.
  private readonly initialParams = this.route.snapshot.queryParamMap;

  protected readonly search = new FormControl(this.initialParams.get('search') ?? '', {
    nonNullable: true,
  });

  protected readonly categories = signal<Category[]>([]);

  /** ADR-0208: the shipped ten translate, anything an Admin typed reads as typed. */
  protected readonly categoryLabel = (category: Category) => categoryLabel(this.i18n, category);

  /** The card reads the same label as the tile that led to it (ADR-0208). */
  protected readonly eventCategoryLabel = (event: EventListItem) =>
    eventCategoryLabel(this.i18n, event);

  /** Free rather than a formatted zero, and the same answer the detail gives. */
  protected readonly priceLabel = (event: EventListItem) =>
    eventPriceLabel(this.i18n, event.price);

  /** The 81, from the API. The same source the venue form reads (ADR-0210). */
  private readonly allCities = signal<City[]>([]);

  /** The canonical names of the cities that actually have a venue. */
  private readonly citiesInUse = signal<Set<string>>(new Set());

  /**
   * What the filter offers: the provinces something is actually scheduled in, named and
   * ordered by the canonical list.
   *
   * Not all 81. A dropdown of seventy-eight provinces with nothing in them is a worse filter
   * than one with three, and the API would answer every one of them with an empty page.
   *
   * The ordering is the part that was wrong before. The list was sorted with a bare .sort(),
   * which is code-point order: Çanakkale and İstanbul came out **after** Zonguldak, at the
   * bottom of the list, because Ç and İ sit past Z in Unicode. Turkish collation puts them
   * where somebody scanning the list would look.
   */
  protected readonly cities = computed(() =>
    this.allCities()
      .filter((city) => this.citiesInUse().has(city.name))
      .map((city) => city.name)
      .sort((a, b) => a.localeCompare(b, 'tr')),
  );
  protected readonly categoryId = signal(this.initialParams.get('categoryId') ?? '');
  protected readonly city = signal(this.initialParams.get('city') ?? '');
  protected readonly page = signal(1);

  protected readonly result = signal<PagedResult<EventListItem> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  protected readonly items = computed(() => this.result()?.items ?? []);
  protected readonly totalCount = computed(() => this.result()?.totalCount ?? 0);
  protected readonly hasPrevious = computed(() => this.result()?.hasPrevious ?? false);
  protected readonly hasNext = computed(() => this.result()?.hasNext ?? false);

  protected readonly isEmpty = computed(
    () => !this.loading() && !this.failed() && this.items().length === 0,
  );

  constructor() {
    this.categoriesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (categories) => this.categories.set(categories),
        // A dropdown that failed to load is not a reason to hide the list.
        error: () => this.categories.set([]),
      });

    this.venuesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (result) =>
          this.citiesInUse.set(new Set(result.items.map((venue) => venue.city))),
        error: () => this.citiesInUse.set(new Set()),
      });

    this.citiesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (cities) => this.allCities.set(cities),
        // A filter that failed to load is not a reason to hide the list.
        error: () => this.allCities.set([]),
      });

    this.search.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe(() => {
        this.page.set(1);
        this.load();
      });

    this.load();
  }

  protected onCategoryChange(value: string): void {
    this.categoryId.set(value);
    this.page.set(1);
    this.load();
  }

  protected onCityChange(value: string): void {
    this.city.set(value);
    this.page.set(1);
    this.load();
  }

  protected goTo(page: number): void {
    this.page.set(page);
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.api
      .list({
        search: this.search.value.trim() || null,
        categoryId: this.categoryId() || null,
        city: this.city() || null,
        page: this.page(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.result.set(result);
          this.loading.set(false);
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }
}
