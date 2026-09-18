import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';

import { FormsModule, ReactiveFormsModule, FormControl } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { PagedResult } from '../../../core/api/paged-result';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { CategoriesApiService } from '../../categories/categories-api.service';
import { Category, categoryLabel } from '../../categories/categories.models';
import { CitiesApiService } from '../../cities/cities-api.service';
import { City } from '../../cities/cities.models';
import { FavouriteButton } from '../../favourites/favourite-button/favourite-button';
import { EventsApiService } from '../events-api.service';
import { EventListItem, EventTimeframe, eventPriceLabel, isInPublicCatalogue } from '../events.models';
import { coverUrlFor } from '../../home/cover-showcase/cover-showcase';
import { LocalisedDatePipe } from '../../../core/i18n/localised-date.pipe';
import { FieldSelect, FieldSelectOption } from '../../../core/forms/field-select/field-select';

/**
 * The public event list: search, category filter, paging.
 *
 * It never filters drafts or cancelled events itself. The API excludes them in the query,
 * which is what makes the hide a guarantee rather than something a screen could forget.
 */
@Component({
  selector: 'app-event-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FieldSelect, FormsModule, LocalisedDatePipe, ReactiveFormsModule, RouterLink, FavouriteButton],
  templateUrl: './event-list.html',
  styleUrl: './event-list.scss',
})
export class EventList {
  private readonly api = inject(EventsApiService);
  private readonly categoriesApi = inject(CategoriesApiService);
  private readonly citiesApi = inject(CitiesApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  /**
   * On `/` the cover carries the headline; the list is catalogue-only.
   *
   * `withComponentInputBinding` writes `undefined` for every input the `/events` route has
   * no param for, which would overwrite this default and hide the title. Anything other
   * than an explicit `false` still means show.
   */
  readonly showHero = input(true, {
    transform: (value: boolean | undefined) => value !== false,
  });

  /**
   * Favouriting is Participant-only (FavouritesController), so the heart is offered only to
   * one - nothing here checks the event itself: favouriting refuses nothing about an event's
   * status, capacity or window (AddFavouriteCommandHandler), so every card qualifies alike.
   */
  protected readonly canFavourite = computed(() => this.auth.role() === 'Participant');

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

  protected readonly categoryOptions = computed((): readonly FieldSelectOption[] => [
    { value: '', label: this.i18n.t('header.allCategories') },
    ...this.categories().map((category) => ({
      value: category.id,
      label: this.categoryLabel(category),
    })),
  ]);

  protected readonly cityOptions = computed((): readonly FieldSelectOption[] => [
    { value: '', label: this.i18n.t('header.allCities') },
    ...this.cities().map((cityOption) => ({ value: cityOption, label: cityOption })),
  ]);

  protected readonly timeframeOptions = computed((): readonly FieldSelectOption[] => [
    { value: '', label: this.i18n.t('eventList.anyTime') },
    { value: 'Upcoming', label: this.i18n.t('eventList.upcoming') },
    { value: 'Past', label: this.i18n.t('eventList.past') },
  ]);

  /** Free rather than a formatted zero, and the same answer the detail gives. */
  protected readonly priceLabel = (event: EventListItem) =>
    eventPriceLabel(this.i18n, event.price);

  /** Free events wear the badge on the photograph; paid ones carry the figure in the body. */
  protected readonly isFree = (event: EventListItem) => event.price === 0;

  /** The wide banner photograph, never the portrait poster (ADR-0212). */
  protected readonly coverUrlFor = coverUrlFor;

  /** Dead URLs this screen has already seen, so a filter reload does not paint them again. */
  private readonly failedCoverUrls = signal<ReadonlySet<string>>(new Set());

  protected readonly coverFailed = (event: EventListItem) => {
    const url = coverUrlFor(event);
    return url !== null && this.failedCoverUrls().has(url);
  };

  /** A dead URL after creation is still possible; drop the photograph area entirely. */
  protected onCoverError(event: EventListItem): void {
    const url = coverUrlFor(event);
    if (url === null) {
      return;
    }

    this.failedCoverUrls.update((failed) => new Set([...failed, url]));
  }

  /** All 81 provinces (ADR-0210), not only the ones with something scheduled - see {@link cities}. */
  private readonly citiesOnOffer = signal<City[]>([]);

  /**
   * What the filter offers: every province, not only the ones something is currently
   * scheduled in.
   *
   * This used to be scoped to provinces with a published event (#177), specifically to avoid
   * seventy-eight empty entries each answering an empty page. Reversed on request: picking an
   * empty province now says so directly (see {@link emptyMessage}) rather than hiding the
   * province from the list, so the dropdown reads as a real map of the country instead of a
   * moving target that gains and loses entries as events are published and finish.
   *
   * The ordering is still worth keeping explicit: a bare `.sort()` is code-point order, and
   * Çanakkale/İstanbul come out **after** Zonguldak in that ordering, because Ç and İ sit past
   * Z in Unicode. Turkish collation puts them where somebody scanning the list would look.
   */
  protected readonly cities = computed(() =>
    this.citiesOnOffer()
      .map((city) => city.name)
      .sort((a, b) => a.localeCompare(b, 'tr')),
  );
  protected readonly categoryId = signal(this.initialParams.get('categoryId') ?? '');
  protected readonly city = signal(this.initialParams.get('city') ?? '');

  /**
   * A price range rather than named bands (ADR-0020 §3): band thresholds would have to be
   * chosen before there is any spread of real prices to choose them from, and a band that
   * turns out wrong reads as though somebody decided it. Empty means unbounded on that side.
   *
   * Kept as the typed strings rather than numbers so an empty box and a zero stay different
   * things - `maxPrice=0` is how somebody asks for free events, and a signal of type number
   * would have to invent a sentinel to tell those apart.
   */
  protected readonly minPrice = signal(this.initialParams.get('minPrice') ?? '');
  protected readonly maxPrice = signal(this.initialParams.get('maxPrice') ?? '');

  /**
   * The timeframe block. Removing it means deleting this line, its handler and its fieldset.
   *
   * **Upcoming unless the URL says otherwise.** #107 asked for this and the first version of
   * the filter missed it: it defaulted to no filter, so the list a participant landed on mixed
   * finished events in with the ones they can still register for, ordered by date, with the
   * past ones first. "Any time" is still in the dropdown - it is a thing somebody can ask for,
   * just not the thing they are given without asking.
   *
   * A link that carries `timeframe=` explicitly still wins, so `?timeframe=Past` opens on the
   * past and nothing that was linkable stops being linkable.
   *
   * A link that carries `date=` instead also counts as "the URL says otherwise": `syncUrl`
   * below never writes a null `timeframe` into the address bar, so a date-only link (the shape
   * picking a date produces) would otherwise come back as `timeframe=Upcoming` on reload and
   * silently override the date - a past day can then only ever answer an empty page.
   */
  protected readonly timeframe = signal(
    this.initialParams.has('timeframe') || this.initialParams.has('date')
      ? readTimeframe(this.initialParams.get('timeframe'))
      : ('Upcoming' as EventTimeframe),
  );

  /**
   * One exact day, `yyyy-MM-dd` straight from `<input type="date">` - a narrower ask than
   * the timeframe block above, so the two are kept mutually exclusive rather than combined:
   * "Past" plus a date next week can only ever answer empty, and that reads as a bug, not as
   * the filter it actually is. Picking a date clears the timeframe and picking a timeframe
   * clears the date, in {@link onDateChange} and {@link onTimeframeChange}.
   */
  protected readonly date = signal(this.initialParams.get('date') ?? '');

  protected readonly page = signal(1);

  protected readonly result = signal<PagedResult<EventListItem> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  /**
   * Why the last request was refused, as a translation key, or null.
   *
   * The client refuses an inverted or negative range before sending it, and the API refuses
   * the same thing with a 400. Both paths land here: the client check is there so the reader
   * is told immediately rather than after a round trip, and the server check is there because
   * it is the one that actually holds - a filter bar is not a validator.
   */
  protected readonly filterError = signal<string | null>(null);

  protected readonly items = computed(() => this.result()?.items ?? []);
  protected readonly totalCount = computed(() => this.result()?.totalCount ?? 0);
  protected readonly hasPrevious = computed(() => this.result()?.hasPrevious ?? false);
  protected readonly hasNext = computed(() => this.result()?.hasNext ?? false);

  protected readonly isEmpty = computed(
    () => !this.loading() && !this.failed() && this.items().length === 0,
  );

  /**
   * What the empty note says. Naming the province directly - "No events in Van yet." - reads as
   * an actual answer to a question somebody asked on purpose; the generic note underneath was
   * written for a search or a price range coming up empty, which is a different kind of blank.
   * Only the city is singled out here: it is the one filter that names a place from a fixed,
   * complete list rather than open text or a range, so "empty" and "not on offer here" are the
   * same fact for it in a way they are not for the others.
   *
   * Only when the city is the ONLY thing narrowing the result, though (caught in review,
   * #256). "No events in Istanbul right now." is a claim about the province itself, and with
   * a search term or a non-default timeframe also applied it can be flatly false - Istanbul
   * has events, they just did not match the rest of the query. The generic note is the
   * accurate one whenever something other than the city did the narrowing.
   */
  protected readonly emptyMessage = computed(() => {
    const city = this.city();
    const onlyCityNarrows =
      !this.appliedSearch().trim() &&
      !this.categoryId() &&
      !this.minPrice() &&
      !this.maxPrice() &&
      !this.date() &&
      this.timeframe() === 'Upcoming';
    return city && onlyCityNarrows
      ? this.i18n.t('eventList.emptyInCity', { city })
      : this.i18n.t('eventList.empty');
  });

  /**
   * The search term the list on screen was actually built from - not what is currently sitting
   * in the box. `search` is a `FormControl`, and a `FormControl`'s `.value` is not a signal, so
   * `emptyMessage` above reading it directly never re-runs when somebody types: pick Adana,
   * then type a search term, and the note kept reading "No events in Adana right now." with the
   * new term already in the URL, because nothing told the computed anything had changed
   * (caught in review, #256). Set in {@link load}, the one place that already marks what the
   * screen is showing results for.
   */
  private readonly appliedSearch = signal(this.initialParams.get('search') ?? '');

  constructor() {
    this.categoriesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (categories) => this.categories.set(categories),
        // A dropdown that failed to load is not a reason to hide the list.
        error: () => this.categories.set([]),
      });

    this.citiesApi
      .list()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (cities) => this.citiesOnOffer.set(cities),
        // A filter that failed to load is not a reason to hide the list.
        error: () => this.citiesOnOffer.set([]),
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

  protected onMinPriceChange(value: string): void {
    this.minPrice.set(value);
    this.page.set(1);
    this.load();
  }

  protected onMaxPriceChange(value: string): void {
    this.maxPrice.set(value);
    this.page.set(1);
    this.load();
  }

  /** The timeframe block. Mutually exclusive with a chosen date - see {@link date}. */
  protected onTimeframeChange(value: string): void {
    this.timeframe.set(readTimeframe(value));
    this.date.set('');
    this.page.set(1);
    this.load();
  }

  /** One exact day. Mutually exclusive with the timeframe block - see {@link date}. */
  protected onDateChange(value: string): void {
    this.date.set(value);
    this.timeframe.set(null);
    this.page.set(1);
    this.load();
  }

  protected goTo(page: number): void {
    this.page.set(page);
    this.load();
  }

  private load(): void {
    const minPrice = parsePrice(this.minPrice());
    const maxPrice = parsePrice(this.maxPrice());

    // Refused here as well as by the API, and for the same reason the API refuses it rather
    // than answering an empty page: an inverted range can only ever be empty, so an empty
    // list would look like an answer instead of a mistake. The API is still the one that
    // decides - this only saves the round trip and says so sooner.
    const problem = describeRangeProblem(this.minPrice(), this.maxPrice(), minPrice, maxPrice);

    if (problem) {
      this.filterError.set(problem);
      this.result.set(null);
      this.loading.set(false);
      this.syncUrl();
      return;
    }

    this.filterError.set(null);
    this.loading.set(true);
    this.failed.set(false);
    this.appliedSearch.set(this.search.value);
    this.syncUrl();

    const day = dateRangeForDay(this.date());

    this.api
      .list({
        search: this.search.value.trim() || null,
        categoryId: this.categoryId() || null,
        city: this.city() || null,
        minPrice,
        maxPrice,
        timeframe: this.timeframe(),
        startingFrom: day?.startingFrom ?? null,
        startingBefore: day?.startingBefore ?? null,
        page: this.page(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          const items = result.items.filter((event) => isInPublicCatalogue(event.status));
          this.result.set(items.length === result.items.length ? result : { ...result, items });
          this.loading.set(false);
        },
        error: (error: unknown) => {
          // A 400 here is a filter the API refused - a bound this screen let through, or one
          // typed straight into the URL. Saying "could not load" for that would send somebody
          // looking for a broken server instead of at the boxes they filled in.
          if (error instanceof HttpErrorResponse && error.status === 400) {
            this.filterError.set('eventList.filterRefused');
          } else {
            this.failed.set(true);
          }

          this.loading.set(false);
        },
      });
  }

  /**
   * Puts the filters in the address bar, so a reload keeps them and the list can be linked to.
   *
   * The screen already read these on the way in - that is how the header's search opens it
   * filtered - but nothing ever wrote them back, so a refresh silently dropped every one.
   * `replaceUrl` keeps typing in the search box out of the back button's history.
   */
  private syncUrl(): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        search: this.search.value.trim() || null,
        categoryId: this.categoryId() || null,
        city: this.city() || null,
        minPrice: this.minPrice().trim() || null,
        maxPrice: this.maxPrice().trim() || null,
        timeframe: this.timeframe(),
        date: this.date() || null,
      },
      replaceUrl: true,
    });
  }
}

/** An empty box is no bound; anything else is read as a number and checked by the caller. */
function parsePrice(value: string): number | null {
  const trimmed = value.trim();

  if (trimmed === '') {
    return null;
  }

  const parsed = Number(trimmed);

  return Number.isFinite(parsed) ? parsed : Number.NaN;
}

/** The translation key for what is wrong with the range, or null when nothing is. */
function describeRangeProblem(
  rawMin: string,
  rawMax: string,
  min: number | null,
  max: number | null,
): string | null {
  if (Number.isNaN(min) || Number.isNaN(max)) {
    return 'eventList.priceNotANumber';
  }

  if ((min !== null && min < 0) || (max !== null && max < 0)) {
    return 'eventList.priceNegative';
  }

  if (min !== null && max !== null && max < min) {
    return 'eventList.priceRangeInverted';
  }

  return null;
}

/** Anything that is not one of the two values is no filter at all, including from the URL. */
function readTimeframe(value: string | null): EventTimeframe | null {
  return value === 'Upcoming' || value === 'Past' ? value : null;
}

/**
 * The local midnight-to-midnight window for one calendar day, as the two bounds
 * `GetPublicEventsQuery` already accepts (`startingFrom`/`startingBefore`) - `null` for an
 * empty or unparseable box, since no date chosen is no filter at all rather than a broken one.
 *
 * Built from local midnight, not `T00:00:00.000Z`: the box picks a calendar day as the visitor
 * sees it, and the cards below render through `LocalisedDatePipe` in the same local time. A UTC
 * window was off by the caller's own UTC offset - proven with the browser set to Tokyo, where an
 * event card reading "24 Oct, 05:00" was missing from the 24th and listed under the 23rd instead.
 */
function dateRangeForDay(value: string): { startingFrom: string; startingBefore: string } | null {
  const trimmed = value.trim();

  if (trimmed === '') {
    return null;
  }

  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(trimmed);

  if (!match) {
    return null;
  }

  const [year, month, day] = match.slice(1).map(Number);
  const start = new Date(year, month - 1, day);
  const next = new Date(year, month - 1, day + 1);

  return { startingFrom: start.toISOString(), startingBefore: next.toISOString() };
}
