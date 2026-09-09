import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { FavouriteButton } from './favourite-button';

const FAVOURITES_URL = `${environment.apiBaseUrl}/api/favourites/mine`;
const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const OTHER_EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';

function favourite(eventId: string) {
  return {
    eventId,
    eventTitle: 'Angular and .NET Meetup',
    categoryName: 'Software',
    categorySlug: 'software',
    venueName: 'Main Auditorium',
    startDate: '2026-10-01T09:00:00+00:00',
    endDate: '2026-10-01T13:00:00+00:00',
    price: 0,
    status: 'Published',
    imageUrl: null,
    createdDate: '2026-09-09T11:00:00+00:00',
  };
}

/**
 * The heart. `FavouritesStore` fetches the caller's whole list on sign-in, so every test signs
 * in first and flushes that one GET before touching the button - the same shape
 * `event-detail.spec.ts` uses for `signInAsParticipant`.
 */
describe('FavouriteButton', () => {
  let fixture: ComponentFixture<FavouriteButton>;
  let http: HttpTestingController;

  const root = (): HTMLButtonElement => fixture.nativeElement.querySelector('.favourite-button');

  function signInAsParticipant(): void {
    TestBed.inject(AuthService).setAccessToken(
      'header.' +
        btoa(
          JSON.stringify({
            sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
            name: 'Pat Participant',
            email: 'pat@eventticket.local',
            role: 'Participant',
            exp: Math.floor(Date.now() / 1000) + 3600,
          }),
        ) +
        '.signature',
    );
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting()],
    });

    http = TestBed.inject(HttpTestingController);
    TestBed.inject(TranslationService).setLanguage('en');
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  /** Signs in, mounts the button, and flushes the store's initial load with the given list. */
  async function mount(initialFavourites: ReturnType<typeof favourite>[]): Promise<void> {
    signInAsParticipant();

    fixture = TestBed.createComponent(FavouriteButton);
    fixture.componentRef.setInput('eventId', EVENT_ID);
    await fixture.whenStable();

    http.expectOne({ method: 'GET', url: FAVOURITES_URL }).flush(initialFavourites);
    await fixture.whenStable();
  }

  async function press(): Promise<void> {
    root().click();
    await fixture.whenStable();
  }

  it('starts unpressed for an event that is not favourited', async () => {
    await mount([]);

    expect(root().getAttribute('aria-pressed')).toBe('false');
  });

  it('starts pressed for an event already on the list', async () => {
    await mount([favourite(EVENT_ID)]);

    expect(root().getAttribute('aria-pressed')).toBe('true');
  });

  it('adds the event on a first click', async () => {
    await mount([]);

    await press();

    const request = http.expectOne({
      method: 'POST',
      url: `${environment.apiBaseUrl}/api/events/${EVENT_ID}/favourite`,
    });
    request.flush([favourite(EVENT_ID)]);
    await fixture.whenStable();

    expect(root().getAttribute('aria-pressed')).toBe('true');
  });

  it('removes the event on a second click', async () => {
    await mount([favourite(EVENT_ID)]);

    await press();

    const request = http.expectOne({
      method: 'DELETE',
      url: `${environment.apiBaseUrl}/api/events/${EVENT_ID}/favourite`,
    });
    request.flush([]);
    await fixture.whenStable();

    expect(root().getAttribute('aria-pressed')).toBe('false');
  });

  it('does not send a second request while the first is still in flight', async () => {
    await mount([]);

    await press();
    http.expectOne({ method: 'POST', url: `${environment.apiBaseUrl}/api/events/${EVENT_ID}/favourite` });

    expect(root().disabled).toBe(true);

    await press();

    http.expectNone({ method: 'POST', url: `${environment.apiBaseUrl}/api/events/${EVENT_ID}/favourite` });
  });

  it('leaves the state as it was when the server refuses', async () => {
    await mount([]);

    await press();
    http
      .expectOne({ method: 'POST', url: `${environment.apiBaseUrl}/api/events/${EVENT_ID}/favourite` })
      .flush('boom', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(root().getAttribute('aria-pressed')).toBe('false');
    expect(root().disabled).toBe(false);
  });

  it('reads other events on the list without disturbing this one', async () => {
    await mount([favourite(OTHER_EVENT_ID)]);

    expect(root().getAttribute('aria-pressed')).toBe('false');
  });
});
