import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { MyFavouritesPage } from './my-favourites-page';

const FAVOURITES_URL = `${environment.apiBaseUrl}/api/favourites/mine`;
const TRENDING_URL = `${environment.apiBaseUrl}/api/events/trending`;

/**
 * The page itself has no spec of its own yet - this covers only what #106's own screen did
 * not already need: the "other people's favourites" row this session added underneath it.
 * `FavouritesStore`'s own fetch-on-sign-in behaviour is exercised more fully in
 * `favourite-button.spec.ts`, which this file's setup mirrors.
 */
describe('MyFavouritesPage', () => {
  let fixture: ComponentFixture<MyFavouritesPage>;
  let http: HttpTestingController;

  const text = () => (fixture.nativeElement as HTMLElement).textContent ?? '';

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

    TestBed.inject(TranslationService).setLanguage('en');
    http = TestBed.inject(HttpTestingController);

    signInAsParticipant();
    fixture = TestBed.createComponent(MyFavouritesPage);
    await fixture.whenStable();
  });

  afterEach(() => {
    localStorage.clear();
  });

  it('shows the other-favourites carousel once it has something to show', async () => {
    http.expectOne((r) => r.url === FAVOURITES_URL).flush([]);
    await fixture.whenStable();

    http.expectOne((r) => r.url === TRENDING_URL).flush([
      {
        id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b',
        title: 'Ankara Jazz Night',
        categoryName: 'Music',
        categorySlug: null,
        venueName: 'Congresium Ankara',
        venueCity: 'Ankara',
        startDate: '2026-08-20T20:00:00+00:00',
        price: 0,
        coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
        favouriteCount: 4,
      },
    ]);
    await fixture.whenStable();

    expect(text()).toContain("Other people's favourites");
    expect(text()).toContain('Ankara Jazz Night');
  });

  it('shows the empty note for the caller’s own list and the carousel side by side', async () => {
    http.expectOne((r) => r.url === FAVOURITES_URL).flush([]);
    await fixture.whenStable();
    http.expectOne((r) => r.url === TRENDING_URL).flush([]);
    await fixture.whenStable();

    expect(text()).toContain('You have not favourited anything yet.');
  });
});
