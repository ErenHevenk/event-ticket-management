import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { VenueManagement } from './venue-management';
import { Venue } from '../venues.models';

/**
 * The screen that exists because the venue API had no way in except Swagger, which is why
 * every venue in the database was in one city. Most of what matters here is that the form
 * posts what was typed and that a refusal from the API reaches the person who caused it.
 */
describe('VenueManagement', () => {
  const url = `${environment.apiBaseUrl}/api/venues`;
  const citiesUrl = `${environment.apiBaseUrl}/api/cities`;

  /** Enough of the 81 to exercise the fold; the real list comes from the API (ADR-0210). */
  const CITIES = [
    { ordinal: 1, name: 'Adana', slug: 'adana' },
    { ordinal: 4, name: 'Ağrı', slug: 'agri' },
    { ordinal: 7, name: 'Ankara', slug: 'ankara' },
    { ordinal: 35, name: 'Antalya', slug: 'antalya' },
    { ordinal: 39, name: 'Isparta', slug: 'isparta' },
    { ordinal: 40, name: 'İstanbul', slug: 'istanbul' },
    { ordinal: 41, name: 'İzmir', slug: 'izmir' },
    { ordinal: 59, name: 'Muğla', slug: 'mugla' },
  ];

  const MAIN: Venue = {
    id: 'v1',
    name: 'Main Auditorium',
    address: 'Teknopark İstanbul, Pendik',
    city: 'İstanbul',
    capacity: 250,
  };

  const ANKARA: Venue = {
    id: 'v2',
    name: 'Kizilay Hall',
    address: 'Kizilay Meydani',
    city: 'Ankara',
    capacity: 80,
  };

  let fixture: ComponentFixture<VenueManagement>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  const field = (id: string): HTMLInputElement => fixture.nativeElement.querySelector(`#${id}`);
  const submit = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('button[type="submit"]');
  const editButtons = (): HTMLButtonElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('tbody button'));

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const page = (venues: Venue[]) => ({
    items: venues, page: 1, pageSize: 100, totalCount: venues.length,
    totalPages: 1, hasPrevious: false, hasNext: false,
  });

  async function load(venues: Venue[] = [MAIN, ANKARA]): Promise<void> {
    fixture = TestBed.createComponent(VenueManagement);
    await fixture.whenStable();

    http.expectOne((r) => r.url === url && r.method === 'GET').flush(page(venues));
    http.expectOne((r) => r.url === citiesUrl && r.method === 'GET').flush(CITIES);

    await fixture.whenStable();
  }

  function openCityList(): void {
    field('venue-city').dispatchEvent(new Event('focus'));
    fixture.detectChanges();
  }

  const cityOptions = (): string[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.field__option') as NodeListOf<HTMLElement>)
      .map((option) => option.textContent!.trim().replace(/\s+/g, ' '));

  /** Sets a control through the DOM so the reactive form actually takes the value. */
  function type(id: string, value: string): void {
    const input = field(id);
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  it('lists the venues it loads', async () => {
    await load();

    expect(text()).toContain('Main Auditorium');
    expect(text()).toContain('Ankara');
    expect(text()).toContain('250');
  });

  it('posts a new venue and reloads the list', async () => {
    await load();

    type('venue-name', 'Bornova Stage');
    type('venue-city', 'İzmir');
    type('venue-address', 'Bornova, İzmir');
    type('venue-capacity', '120');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    const request = http.expectOne((r) => r.url === url && r.method === 'POST');
    expect(request.request.body).toEqual({
      name: 'Bornova Stage',
      city: 'İzmir',
      address: 'Bornova, İzmir',
      capacity: 120,
    });

    request.flush({ ...MAIN, id: 'v3', name: 'Bornova Stage', city: 'İzmir' });
    await fixture.whenStable();

    // A venue nobody can see afterwards is a venue nobody trusts was saved.
    http.expectOne((r) => r.url === url && r.method === 'GET').flush({
      items: [MAIN], page: 1, pageSize: 100, totalCount: 1, totalPages: 1, hasPrevious: false, hasNext: false,
    });
    await fixture.whenStable();
  });

  it('puts to the venue it is editing rather than posting a second one', async () => {
    await load();

    editButtons()[0].click();
    await fixture.whenStable();

    // The form is filled from the row, so a rename does not have to retype the address.
    expect(field('venue-name').value).toBe('Main Auditorium');
    expect(field('venue-city').value).toBe('İstanbul');

    type('venue-capacity', '300');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    const request = http.expectOne((r) => r.url === `${url}/v1` && r.method === 'PUT');
    expect(request.request.body.capacity).toBe(300);

    request.flush({ ...MAIN, capacity: 300 });
    await fixture.whenStable();

    http.expectOne((r) => r.url === url && r.method === 'GET').flush({
      items: [{ ...MAIN, capacity: 300 }], page: 1, pageSize: 100, totalCount: 1, totalPages: 1, hasPrevious: false, hasNext: false,
    });
    await fixture.whenStable();
  });

  it('shows the refusal the API wrote rather than one of its own', async () => {
    // "Capacity cannot be set below the 40 seats an event already holds" is worth more to an
    // admin than "the venue could not be saved".
    await load();

    type('venue-name', 'X');
    type('venue-city', 'Ankara');
    type('venue-address', 'Z');
    type('venue-capacity', '1');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    http.expectOne((r) => r.method === 'POST').flush(
      { detail: 'Capacity cannot be set below the 40 seats an event already holds.' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(text()).toContain('40 seats an event already holds');
  });

  it('offers every province, in the order the API answers in', async () => {
    // The list is not built from the venues that already exist any more, and there is no copy
    // of it on this side: it comes from GET /api/cities (ADR-0210).
    await load();

    openCityList();

    expect(cityOptions().slice(0, 3)).toEqual(['Adana', 'Ağrı', 'Ankara']);
    expect(cityOptions()).toHaveLength(CITIES.length);
  });

  it('narrows the list as a province is typed', async () => {
    await load();

    type('venue-city', 'an');
    await fixture.whenStable();

    expect(cityOptions()).toEqual(['Ankara', 'Antalya']);
  });

  it('finds a province typed without its Turkish letters', async () => {
    // "agri" has to find Ağrı and "istanbul" has to find İstanbul. A toLowerCase() match
    // finds neither, which is the whole reason the fold has its own table.
    await load();

    type('venue-city', 'agri');
    await fixture.whenStable();

    expect(cityOptions()).toEqual(['Ağrı']);
  });

  it.each(['istanbul', 'ISTANBUL', 'İstanbul', 'ıstanbul'])(
    'resolves "%s" to the one province it names',
    async (typed) => {
      await load();

      type('venue-city', typed);
      await fixture.whenStable();

      expect(cityOptions()).toEqual(['İstanbul']);
    },
  );

  it('sends the canonical spelling, not what was typed', async () => {
    await load();

    type('venue-name', 'Bornova Stage');
    type('venue-city', 'izmir');
    type('venue-address', 'Bornova');
    type('venue-capacity', '120');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    const request = http.expectOne((r) => r.url === url && r.method === 'POST');
    expect(request.request.body.city).toBe('İzmir');

    request.flush({ ...MAIN, id: 'v3', name: 'Bornova Stage', city: 'İzmir' });
    await fixture.whenStable();
    http.expectOne((r) => r.url === url && r.method === 'GET').flush(page([MAIN]));
    await fixture.whenStable();
  });

  it('picks the province from the list when one is clicked', async () => {
    await load();

    type('venue-city', 'muğ');
    await fixture.whenStable();

    (fixture.nativeElement.querySelector('.field__option') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(field('venue-city').value).toBe('Muğla');
  });

  it('refuses to save something that names no province', async () => {
    // The free-text box would have posted this and been told 400. There is no way to type a
    // city that is not on the list any more.
    await load();

    type('venue-name', 'Nowhere Hall');
    type('venue-city', 'Atlantis');
    type('venue-address', 'Somewhere');
    type('venue-capacity', '10');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    http.expectNone((r) => r.method === 'POST');
    expect(text()).toContain('not one of the 81 provinces');
  });

  it('refuses a district, which is a real place and still not a province', async () => {
    await load();

    type('venue-city', 'Konyaaltı');
    await fixture.whenStable();

    expect(text()).toContain('not one of the 81 provinces');
  });

  it('says nothing about provinces while the box is still empty', async () => {
    // An untouched form should not be scolded, and "required" is a different complaint from
    // "that is not a province".
    await load();

    expect(text()).not.toContain('not one of the 81 provinces');
  });

  it('keeps the save button live on an invalid form', async () => {
    // The asymmetry #88 settled: pressing save is how somebody asks what is missing, so the
    // button stays alive and the answer arrives underneath the field.
    await load();

    type('venue-city', 'Atlantis');
    await fixture.whenStable();

    expect(submit().disabled).toBe(false);
  });

  it('shows the stored spelling when an existing venue is edited', async () => {
    await load();

    editButtons()[0].click();
    await fixture.whenStable();

    expect(field('venue-city').value).toBe('İstanbul');
  });

  it('says so when the province list cannot be loaded, rather than locking the form', async () => {
    // An Admin who cannot load the list still needs to know why the box refuses everything.
    fixture = TestBed.createComponent(VenueManagement);
    await fixture.whenStable();

    http.expectOne((r) => r.url === url && r.method === 'GET').flush(page([MAIN]));
    http
      .expectOne((r) => r.url === citiesUrl && r.method === 'GET')
      .flush({}, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('province list could not be loaded');
    expect(field('venue-name').disabled).toBe(false);
  });

  it('says so when the venue list cannot be loaded', async () => {
    fixture = TestBed.createComponent(VenueManagement);
    await fixture.whenStable();

    http.expectOne((r) => r.url === url).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne((r) => r.url === citiesUrl).flush(CITIES);
    await fixture.whenStable();

    expect(text()).toContain('could not be loaded');
  });

  // jsdom has no layout, and it does not resolve Angular's scoped selectors either, so no spec
  // can show that the page stops scrolling sideways on a phone - that was measured in a browser.
  // What a spec can pin is the rule the fix rests on, in the stylesheet this component emits.
  it('keeps the table scroll box the containing block of the hidden actions label', async () => {
    await load();

    // Without it the absolutely positioned label is laid out against the page, past the scroll
    // box's right edge, and widens the whole document.
    expect(componentRule('.venues__scroll')).toMatch(/position:\s*relative/);
  });
});

/** The declarations emitted for one selector of a component's own stylesheet. */
function componentRule(selector: string): string {
  const css = Array.from(document.head.querySelectorAll('style'), (style) => style.textContent ?? '').join('\n');
  const escaped = selector.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  return css.match(new RegExp(`${escaped}\\[_ngcontent-[^\\]]+\\]\\s*\\{([^}]*)\\}`))?.[1] ?? '';
}
