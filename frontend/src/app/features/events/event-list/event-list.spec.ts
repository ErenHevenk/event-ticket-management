import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { chooseFieldSelect, fieldSelectOptionLabels } from '../../../core/forms/field-select/field-select.spec-helper';
import { TranslationService } from '../../../core/i18n/translation.service';
import { EventList } from './event-list';

/**
 * The participant-facing list. It had no spec at all, which is how the card kept printing an
 * untranslated category name while the discovery tile that led to it read in the chosen
 * language - ADR-0208's whole point, missed one click away from where it was implemented.
 */
/**
 * What GET /api/cities answers: the full province catalogue (ADR-0210), not narrowed to
 * provinces with something scheduled. Four rather than the real 81, for brevity - and chosen
 * for the ordering trap either way: Ç and İ sit past Z in Unicode, so a bare .sort() put
 * Çanakkale and İstanbul below Zonguldak, at the bottom of the dropdown.
 *
 * Deliberately not in display order: the server answers in the canonical list's order and the
 * screen is what applies Turkish collation, so a fixture already sorted would prove nothing.
 */
const CITIES = [
  { ordinal: 7, name: 'Ankara', slug: 'ankara' },
  { ordinal: 17, name: 'Çanakkale', slug: 'canakkale' },
  { ordinal: 40, name: 'İstanbul', slug: 'istanbul' },
  { ordinal: 81, name: 'Zonguldak', slug: 'zonguldak' },
];

describe('EventList', () => {
  const api = environment.apiBaseUrl;

  let fixture: ComponentFixture<EventList>;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EventList],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(EventList);
    http = TestBed.inject(HttpTestingController);

    // Persisted, so a test that changes it would otherwise decide what the next one sees.
    TestBed.inject(TranslationService).setLanguage('en');
  });

  afterEach(() => {
    http.verify();
    TestBed.inject(TranslationService).setLanguage('en');
  });

  /** Answers the loads the screen fires on creation, then renders. */
  function load(overrides: Record<string, unknown> = {}): void {
    fixture.detectChanges();

    http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);
    http.expectOne((r) => r.url === `${api}/api/cities`).flush(CITIES);

    http.expectOne((r) => r.url === `${api}/api/events`).flush({
      items: [
        {
          id: 'event-1',
          title: 'Istanbul Angular Summit',
          categoryId: 'category-1',
          categoryName: 'Cinema',
          categorySlug: 'cinema',
          venueId: 'venue-1',
          venueName: 'Main Auditorium',
          startDate: '2026-10-15T10:00:00Z',
          endDate: '2026-10-15T14:00:00Z',
          registrationStartDate: '2026-09-15T00:00:00Z',
          registrationEndDate: '2026-10-15T10:00:00Z',
          capacity: 100,
          price: 0,
          status: 'Published',
          rejectionReason: null,
          coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
          posterImageUrl: 'https://cdn.example.com/events/poster.jpg',
          ...overrides,
        },
      ],
      page: 1, pageSize: 20, totalCount: 1, totalPages: 1,
      hasPrevious: false, hasNext: false,
    });

    fixture.detectChanges();
  }

  const emptyEvents = () => ({
    items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0,
    hasPrevious: false, hasNext: false,
  });

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  function input(selector: string, value: string): void {
    const element = fixture.nativeElement.querySelector(selector) as HTMLInputElement;
    element.value = value;
    element.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }

  /**
   * Fills the boxes and answers whatever that caused.
   *
   * Each box fires its own request, so filling two of them fires two - the first with only
   * one bound set. The assertions are about the last one, which is the state the reader
   * actually ends up in; the earlier ones are answered so the verify in afterEach stays
   * meaningful. Returns null when the filters were refused before anything was sent.
   */
  function applyFilters(values: {
    minPrice?: string;
    maxPrice?: string;
    timeframe?: string;
    date?: string;
  }) {
    if (values.minPrice !== undefined) {
      input('#event-min-price', values.minPrice);
    }

    if (values.maxPrice !== undefined) {
      input('#event-max-price', values.maxPrice);
    }

    if (values.timeframe !== undefined) {
      selectTimeframe(values.timeframe);
    }

    if (values.date !== undefined) {
      input('#event-date', values.date);
    }

    const requests = http.match((r) => r.url === `${api}/api/events`);

    for (const request of requests) {
      request.flush(emptyPage());
    }

    fixture.detectChanges();

    return requests.at(-1) ?? null;
  }

  /** The parameters the last request actually carried. */
  function paramsOf(request: ReturnType<typeof applyFilters>) {
    if (!request) {
      throw new Error('no request was made');
    }

    return request.request.params;
  }

  function selectTimeframe(value: string): void {
    const known = new Set(['', 'Upcoming', 'Past']);
    if (!known.has(value)) {
      // A mangled query param can carry anything; the UI only offers the three above.
      (fixture.componentInstance as unknown as { onTimeframeChange(value: string): void }).onTimeframeChange(
        value,
      );
      fixture.detectChanges();
      return;
    }

    chooseFieldSelect(fixture.nativeElement, '#event-timeframe', value, () => fixture.detectChanges());
  }

  function queryParams(): Record<string, string> {
    const router = TestBed.inject(Router);
    return router.parseUrl(router.url).queryParams;
  }

  function emptyPage() {
    return {
      items: [],
      page: 1,
      pageSize: 12,
      totalCount: 0,
      totalPages: 0,
      hasPrevious: false,
      hasNext: false,
    };
  }

  it('lists what the API returned', () => {
    load();

    expect(text()).toContain('Istanbul Angular Summit');
    expect(text()).not.toContain('Main Auditorium');
    expect(text()).not.toContain('Cinema');
  });

  it('keeps the page title when the router binds showHero as undefined', () => {
    fixture.componentRef.setInput('showHero', undefined);
    load();

    expect(text()).toContain('Events');
    expect(fixture.nativeElement.querySelector('.events__hero')).not.toBeNull();
  });

  it('hides the page title when the home catalogue asks it to', () => {
    fixture.componentRef.setInput('showHero', false);
    load();

    expect(fixture.nativeElement.querySelector('.events__hero')).toBeNull();
  });

  it('shows each card cover photograph', () => {
    load();

    const image = fixture.nativeElement.querySelector('.events__cover') as HTMLImageElement;

    expect(image.src).toBe('https://cdn.example.com/events/cover.jpg');
  });

  it('drops the photograph area when a cover fails to load, rather than leaving an empty box', () => {
    load();

    const image = fixture.nativeElement.querySelector('.events__cover') as HTMLImageElement;

    image.dispatchEvent(new Event('error'));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.events__media')).toBeNull();
    expect(fixture.nativeElement.querySelector('.events__cover')).toBeNull();
  });

  it('shows what a ticket costs on the card', () => {
    // The card is where a participant chooses, so the price has to be on it - the price was
    // settable from the form and readable nowhere before this.
    load({ price: 250 });

    expect(text()).toContain('250.00 ₺');
  });

  it('wears a free badge on the photograph rather than a formatted zero in the body', () => {
    load({ price: 0 });

    const badge = fixture.nativeElement.querySelector('.events__price-badge') as HTMLElement;

    expect(badge.textContent?.trim()).toBe('Free');
    expect(fixture.nativeElement.querySelector('.events__price')).toBeNull();
    expect(text()).not.toContain('₺');
  });

  it('gives the card the same price the detail will', async () => {
    // The card and the detail are one click apart and read the same helper, so this pins the
    // agreement rather than the format: two implementations would drift, as the category
    // label did between the tile and the card.
    load({ price: 1234.5 });

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('1.234,50 ₺');
  });

  it('translates the free badge too', async () => {
    load({ price: 0 });

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    const badge = fixture.nativeElement.querySelector('.events__price-badge') as HTMLElement;

    expect(badge.textContent?.trim()).toBe('Ücretsiz');
    expect(text(), '"Free" survived the switch to Turkish').not.toContain('Free');
  });

  it('does not show the published status badge on the card', () => {
    load();

    expect(fixture.nativeElement.querySelector('app-event-status-badge')).toBeNull();
  });

  describe('the price range', () => {
    it('sends neither bound when both boxes are empty', () => {
      load();

      const params = paramsOf(applyFilters({ minPrice: '' }));

      expect(params.has('minPrice')).toBe(false);
      expect(params.has('maxPrice')).toBe(false);
    });

    it('sends only the bound that was filled in', () => {
      load();

      const params = paramsOf(applyFilters({ minPrice: '50' }));

      expect(params.get('minPrice')).toBe('50');
      expect(params.has('maxPrice')).toBe(false);
    });

    it('sends a maximum of zero, which is how somebody asks for free events', () => {
      // The case a truthiness check would silently drop, and the one the filter is most
      // likely to be used for.
      load();

      expect(paramsOf(applyFilters({ maxPrice: '0' })).get('maxPrice')).toBe('0');
    });

    it('sends both bounds together', () => {
      load();

      const params = paramsOf(applyFilters({ minPrice: '50', maxPrice: '200' }));

      expect(params.get('minPrice')).toBe('50');
      expect(params.get('maxPrice')).toBe('200');
    });

    it('does not ask at all for an inverted range, and says why', () => {
      // An inverted range can only ever be empty, so sending it would answer a mistake with
      // something that looks like a result.
      load();
      applyFilters({ minPrice: '200' });

      const request = applyFilters({ maxPrice: '50' });

      expect(request).toBeNull();
      expect(text()).toContain('The highest price cannot be below the lowest.');
    });

    it('does not ask for a negative bound either', () => {
      load();

      const request = applyFilters({ minPrice: '-5' });

      expect(request).toBeNull();
      expect(text()).toContain('A price cannot be negative.');
    });

    it('asks again as soon as the range makes sense', () => {
      // The refusal has to be a state the reader can leave, not a dead end.
      load();
      applyFilters({ minPrice: '200' });
      applyFilters({ maxPrice: '50' });

      const params = paramsOf(applyFilters({ maxPrice: '500' }));

      expect(params.get('maxPrice')).toBe('500');
      expect(text()).not.toContain('cannot be below');
    });

    it('blames the filters rather than the server when the API refuses them', () => {
      // A bound typed straight into the URL reaches the API without passing these boxes.
      // Reporting that as "could not load" would send somebody looking for a broken server.
      load();

      input('#event-min-price', '10');
      http
        .expectOne((r) => r.url === `${api}/api/events`)
        .flush({ title: 'Bad Request' }, { status: 400, statusText: 'Bad Request' });
      fixture.detectChanges();

      expect(text()).toContain('These filters were refused');
      expect(text()).not.toContain('Could not load');
    });
  });

  describe('what the list opens on', () => {
    it('asks for upcoming events without being told to', () => {
      // #107: somebody who has chosen nothing should be looking at what they can still
      // register for. The first version of this filter defaulted to no filter, so the list
      // opened on finished events mixed in with the rest - and because it is soonest-first,
      // the finished ones came first.
      fixture.detectChanges();

      http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);
      http.expectOne((r) => r.url === `${api}/api/cities`).flush(CITIES);

      const request = http.expectOne((r) => r.url === `${api}/api/events`);

      expect(request.request.params.get('timeframe')).toBe('Upcoming');
      request.flush(emptyPage());
      fixture.detectChanges();
    });

    it('still lets somebody ask for all of time', () => {
      // "Any time" is a thing that can be asked for; it is just not what somebody is given
      // without asking.
      load();

      expect(paramsOf(applyFilters({ timeframe: '' })).has('timeframe')).toBe(false);
    });
  });

  describe('the timeframe', () => {
    it('sends Upcoming when nothing has been chosen, and nothing once it is cleared', () => {
      // This asserted "no timeframe" until #107's default landed. Both halves matter: the
      // list opens on upcoming, and "any time" is still reachable and still means no filter.
      load();

      expect(paramsOf(applyFilters({ minPrice: '' })).get('timeframe')).toBe('Upcoming');
      expect(paramsOf(applyFilters({ timeframe: '' })).has('timeframe')).toBe(false);
    });

    it('sends the timeframe that was chosen', () => {
      load();

      expect(paramsOf(applyFilters({ timeframe: 'Past' })).get('timeframe')).toBe('Past');
    });

    it('drops a timeframe that is not one of the two, rather than passing it on', () => {
      // Anything can arrive in a query parameter, and the API answers 400 for a timeframe it
      // does not know. Dropping it here means a mangled link still shows the list.
      load();

      expect(paramsOf(applyFilters({ timeframe: 'Yesterday' })).has('timeframe')).toBe(false);
    });
  });

  describe('a specific date', () => {
    it('sends the whole local day as a startingFrom/startingBefore pair, and drops the timeframe', () => {
      // Upcoming vs. Past is a coarse answer to the same question one exact day answers more
      // precisely - keeping both would let somebody ask for a Tuesday next month while the
      // timeframe still said Past, which the API can only ever answer empty.
      //
      // Local midnight, not UTC midnight: the cards below render the same day through
      // LocalisedDatePipe in the browser's own local time, so the window has to agree with
      // that or the boundary hours of the day are wrong on either end.
      load();

      const params = paramsOf(applyFilters({ date: '2026-11-20' }));

      expect(params.get('startingFrom')).toBe(new Date(2026, 10, 20).toISOString());
      expect(params.get('startingBefore')).toBe(new Date(2026, 10, 21).toISOString());
      expect(params.has('timeframe')).toBe(false);
    });

    it('clearing the date sends no startingFrom/startingBefore at all', () => {
      load();
      applyFilters({ date: '2026-11-20' });

      const params = paramsOf(applyFilters({ date: '' }));

      expect(params.has('startingFrom')).toBe(false);
      expect(params.has('startingBefore')).toBe(false);
    });

    it('choosing a timeframe after a date drops the date', async () => {
      load();
      applyFilters({ date: '2026-11-20' });

      const params = paramsOf(applyFilters({ timeframe: 'Past' }));
      await fixture.whenStable();

      expect(params.has('startingFrom')).toBe(false);
      expect(params.has('startingBefore')).toBe(false);
      expect(queryParams()['date']).toBeUndefined();
    });

    it('is in the address bar so a reload keeps it', async () => {
      load();

      applyFilters({ date: '2026-11-20' });
      await fixture.whenStable();

      expect(queryParams()['date']).toBe('2026-11-20');
      expect(queryParams()['timeframe']).toBeUndefined();
    });

    it('a link that carries only a date does not bring the Upcoming default back with it', async () => {
      // syncUrl never writes a null timeframe into the address bar, so a date-only link (the
      // shape picking a date produces) opened on its own with no timeframe param at all - and
      // no timeframe param otherwise means Upcoming, which a past day can then only answer empty.
      load();
      fixture.destroy();
      await TestBed.inject(Router).navigateByUrl('/?date=2026-09-10');
      fixture = TestBed.createComponent(EventList);
      fixture.detectChanges();
      http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);
      // No second /api/cities request: CitiesApiService shares and replays the one from
      // load() above - the same injector, and the same reason the venue form and this
      // screen only cost one request between them in the real app.
      const request = http.expectOne((r) => r.url === `${api}/api/events`);

      expect(request.request.params.has('startingFrom')).toBe(true);
      expect(request.request.params.has('timeframe')).toBe(false);
      request.flush(emptyEvents());
    });
  });

  describe('the address bar', () => {
    it('carries the filters, so a reload keeps them', async () => {
      // The screen always read these on the way in - that is how the header's search opens it
      // filtered - but nothing wrote them back, so a refresh dropped every one.
      load();

      applyFilters({ minPrice: '50', maxPrice: '200', timeframe: 'Upcoming' });
      await fixture.whenStable();

      expect(queryParams()['minPrice']).toBe('50');
      expect(queryParams()['maxPrice']).toBe('200');
      expect(queryParams()['timeframe']).toBe('Upcoming');
    });

    it('leaves out a filter that is not set rather than carrying an empty one', async () => {
      load();

      applyFilters({ minPrice: '50' });
      await fixture.whenStable();

      expect(queryParams()['minPrice']).toBe('50');
      expect(queryParams()['maxPrice']).toBeUndefined();

      // The timeframe is in the address bar even though nobody touched it, because the
      // list is genuinely filtered to upcoming - a URL that did not say so would not
      // reproduce the page it came from.
      expect(queryParams()['timeframe']).toBe('Upcoming');
    });
  });

  describe('the city filter', () => {
    const cityOptions = (): string[] =>
      fieldSelectOptionLabels(fixture.nativeElement, '#event-city', () => fixture.detectChanges());

    const chooseCity = (value: string): void => {
      chooseFieldSelect(fixture.nativeElement, '#event-city', value, () => fixture.detectChanges());
    };

    it('asks the full province catalogue, not just the provinces with something scheduled', () => {
      // GET /api/cities, not GET /api/events/cities - the same 81-province catalogue the venue
      // form uses (ADR-0210), reversing the earlier #177 narrowing. load() itself already pins
      // the URL (a stray call to the old endpoint would leave this request unanswered), so what
      // this test pins is that whatever the catalogue returns is exactly what is offered - no
      // client-side re-narrowing back down to "provinces with an event" on top of it.
      load();

      expect(cityOptions()).not.toContain('Samsun');
      expect(cityOptions()).toHaveLength(5); // the four seeded, plus "all cities"
    });

    it('orders them the way somebody scanning the list would expect', () => {
      // The bug this replaces: a bare .sort() is code-point order, so Çanakkale and İstanbul
      // came out after Zonguldak, at the bottom.
      load();

      expect(cityOptions().slice(1)).toEqual(['Ankara', 'Çanakkale', 'İstanbul', 'Zonguldak']);
    });

    it('sends the canonical name the API stores', () => {
      load();

      chooseCity('İstanbul');

      expect(http.expectOne((r) => r.url === `${api}/api/events`).request.params.get('city'))
        .toBe('İstanbul');
    });

    it('keeps the current cards while a new filter is loading', () => {
      load();

      chooseCity('İstanbul');
      fixture.detectChanges();

      expect(text()).toContain('Istanbul Angular Summit');
      expect(text()).not.toContain('Loading events');

      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
    });

    it('sends no city parameter at all for "all cities"', () => {
      // An empty string is not the same as no filter: the API would refuse it as a city that
      // names no province.
      load();

      chooseCity('İstanbul');
      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
      fixture.detectChanges();

      chooseCity('');

      expect(http.expectOne((r) => r.url === `${api}/api/events`).request.params.has('city'))
        .toBe(false);
    });

    it('names the empty province directly rather than the generic message', () => {
      // Now that the dropdown offers every province rather than only the ones with something
      // in them, picking an empty one is an expected, everyday outcome - not the same kind of
      // blank a search or a price range coming up empty is.
      load();

      chooseCity('Zonguldak');
      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
      fixture.detectChanges();

      expect(text()).toContain('No events in Zonguldak right now.');
      expect(text()).not.toContain('No events match what you are looking for.');
    });

    it('falls back to the generic empty message when no city is chosen', () => {
      // applyFilters() already flushes with an empty page (see its own definition).
      load();

      applyFilters({ minPrice: '900' });

      expect(text()).toContain('No events match what you are looking for.');
    });

    it('falls back to the generic message when a search term also narrows the result', async () => {
      // "No events in Istanbul" is a claim about the province itself - false the moment
      // something else besides the city could be why this particular query came up empty.
      // Loaded from a URL rather than typed into the search box: the box debounces for 300ms
      // of real time with no fake-timer setup in this file, so a link is the reliable way to
      // land on "city plus search" without waiting on it.
      load();
      fixture.destroy();
      await TestBed.inject(Router).navigateByUrl('/?city=İstanbul&search=zzzzqqq');
      fixture = TestBed.createComponent(EventList);
      fixture.detectChanges();
      http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);
      // No second /api/cities request: CitiesApiService shares and replays the one from
      // load() above - same injector, same reason the "date-only link" test above skips it too.
      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
      fixture.detectChanges();

      expect(text()).toContain('No events match what you are looking for.');
      expect(text()).not.toContain('No events in İstanbul right now.');
    });

    it('falls back to the generic message when the timeframe also narrows the result', () => {
      load();

      chooseCity('İstanbul');
      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
      fixture.detectChanges();

      applyFilters({ timeframe: 'Past' });

      expect(text()).toContain('No events match what you are looking for.');
      expect(text()).not.toContain('No events in İstanbul right now.');
    });

    it('falls back to the generic message when a price bound also narrows the result', () => {
      load();

      chooseCity('İstanbul');
      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
      fixture.detectChanges();

      applyFilters({ minPrice: '900' });

      expect(text()).toContain('No events match what you are looking for.');
      expect(text()).not.toContain('No events in İstanbul right now.');
    });

    it('falls back to the generic message when a category also narrows the result', () => {
      // No UI helper for this one - app-field-select's own option labels are the category
      // names the categories fixture supplies, and this describe block never loads any -
      // calling the handler directly is the same thing `selectTimeframe`'s own fallback does
      // for a value the dropdown does not offer.
      load();

      chooseCity('İstanbul');
      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
      fixture.detectChanges();

      (fixture.componentInstance as unknown as { onCategoryChange(value: string): void })
        .onCategoryChange('category-1');
      fixture.detectChanges();
      http.expectOne((r) => r.url === `${api}/api/events`).flush(emptyEvents());
      fixture.detectChanges();

      expect(text()).toContain('No events match what you are looking for.');
      expect(text()).not.toContain('No events in İstanbul right now.');
    });
  });
});
