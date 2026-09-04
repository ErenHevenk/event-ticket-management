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

  const MAIN: Venue = {
    id: 'v1',
    name: 'Main Auditorium',
    address: 'Teknopark Istanbul, Pendik',
    city: 'Istanbul',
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

  async function load(venues: Venue[] = [MAIN, ANKARA]): Promise<void> {
    fixture = TestBed.createComponent(VenueManagement);
    await fixture.whenStable();

    http
      .expectOne((r) => r.url === url && r.method === 'GET')
      .flush({ items: venues, page: 1, pageSize: 100, totalCount: venues.length, totalPages: 1, hasPrevious: false, hasNext: false });

    await fixture.whenStable();
  }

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
    type('venue-city', 'Izmir');
    type('venue-address', 'Bornova, Izmir');
    type('venue-capacity', '120');
    await fixture.whenStable();

    submit().click();
    await fixture.whenStable();

    const request = http.expectOne((r) => r.url === url && r.method === 'POST');
    expect(request.request.body).toEqual({
      name: 'Bornova Stage',
      city: 'Izmir',
      address: 'Bornova, Izmir',
      capacity: 120,
    });

    request.flush({ ...MAIN, id: 'v3', name: 'Bornova Stage', city: 'Izmir' });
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
    expect(field('venue-city').value).toBe('Istanbul');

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
    type('venue-city', 'Y');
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

  it('offers the cities that already exist as suggestions', async () => {
    // Free text with no lookup behind it drifts into Istanbul, istanbul and İstanbul.
    await load();

    const options = Array.from(
      fixture.nativeElement.querySelectorAll('#venue-known-cities option') as NodeListOf<HTMLOptionElement>,
    ).map((option) => option.value);

    expect(options).toEqual(['Ankara', 'Istanbul']);
  });

  it('says so when the list cannot be loaded', async () => {
    fixture = TestBed.createComponent(VenueManagement);
    await fixture.whenStable();

    http.expectOne((r) => r.url === url).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('could not be loaded');
  });
});
