import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { TrendingCarousel } from './trending-carousel';

const TRENDING_URL = `${environment.apiBaseUrl}/api/events/trending`;

function trendingEvent(overrides: Partial<Record<string, unknown>> = {}) {
  return {
    id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b',
    title: 'Midnight Echoes',
    categoryName: 'Music',
    categorySlug: null,
    venueName: 'Main Auditorium',
    venueCity: 'İstanbul',
    startDate: '2026-11-15T19:00:00+00:00',
    price: 0,
    coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
    favouriteCount: 1,
    ...overrides,
  };
}

/**
 * `FavouriteButton` mounted inside this row also fetches the caller's own favourites
 * (`FavouritesStore`) as soon as it is Participant-signed-in - every "signed in" test flushes
 * that GET too, the same shape `favourite-button.spec.ts` uses on its own.
 */
describe('TrendingCarousel', () => {
  let fixture: ComponentFixture<TrendingCarousel>;
  let http: HttpTestingController;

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
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    TestBed.inject(TranslationService).setLanguage('en');
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  async function mount(): Promise<void> {
    fixture = TestBed.createComponent(TrendingCarousel);
    fixture.componentRef.setInput('heading', "Other people's favourites");
    await fixture.whenStable();
  }

  function flushTrending(items: ReturnType<typeof trendingEvent>[]): void {
    http.expectOne((r) => r.url === TRENDING_URL).flush(items);
  }

  function flushOwnFavourites(): void {
    http.expectOne((r) => r.url === `${environment.apiBaseUrl}/api/favourites/mine`).flush([]);
  }

  it('renders nothing while the request is in flight', async () => {
    await mount();

    expect(fixture.nativeElement.querySelector('.trending-carousel')).toBeNull();

    flushTrending([trendingEvent()]);
    await fixture.whenStable();
  });

  it('renders nothing when there is nothing trending', async () => {
    await mount();
    flushTrending([]);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.trending-carousel')).toBeNull();
  });

  it('renders nothing when the request fails, rather than showing an error', async () => {
    await mount();
    http.expectOne((r) => r.url === TRENDING_URL).flush('boom', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.trending-carousel')).toBeNull();
  });

  it('shows the given heading and one card per item', async () => {
    await mount();
    flushTrending([trendingEvent(), trendingEvent({ id: 'other-event', title: 'Ankara Jazz Night' })]);
    await fixture.whenStable();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain("Other people's favourites");
    expect(text).toContain('Midnight Echoes');
    expect(text).toContain('Ankara Jazz Night');
  });

  it('says how many people favourited it, singular for one', async () => {
    await mount();
    flushTrending([trendingEvent({ favouriteCount: 1 })]);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('1 person favourited this');
  });

  it('says how many people favourited it, plural for more than one', async () => {
    await mount();
    flushTrending([trendingEvent({ favouriteCount: 5 })]);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('5 people favourited this');
  });

  it('offers no favourite heart to a signed-out visitor', async () => {
    await mount();
    flushTrending([trendingEvent()]);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('app-favourite-button')).toBeNull();
  });

  it('offers a favourite heart to a signed-in participant', async () => {
    // FavouriteButton (and the FavouritesStore fetch behind it) only mounts once a card
    // exists to put it on - trending has to resolve first.
    signInAsParticipant();
    await mount();
    flushTrending([trendingEvent()]);
    await fixture.whenStable();
    flushOwnFavourites();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('app-favourite-button')).not.toBeNull();
  });

  it('scrolls the track forward and back on the arrow buttons', async () => {
    await mount();
    flushTrending([trendingEvent()]);
    await fixture.whenStable();

    const track = fixture.nativeElement.querySelector('.trending-carousel__track') as HTMLElement;
    // jsdom does no layout, so clientWidth is always 0 - given a real one here the same way a
    // real browser would report the track's actual rendered width.
    Object.defineProperty(track, 'clientWidth', { value: 900 });
    let lastCall: ScrollToOptions | undefined;
    (track.scrollBy as unknown) = (options: ScrollToOptions) => {
      lastCall = options;
    };

    const [previous, next] = fixture.nativeElement.querySelectorAll('.trending-carousel__arrow');

    (next as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(lastCall?.left).toBeGreaterThan(0);

    (previous as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(lastCall?.left).toBeLessThan(0);
  });
});
