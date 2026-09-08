import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TranslationService } from '../../../core/i18n/translation.service';
import { EventList } from './event-list';

/**
 * The participant-facing list. It had no spec at all, which is how the card kept printing an
 * untranslated category name while the discovery tile that led to it read in the chosen
 * language - ADR-0208's whole point, missed one click away from where it was implemented.
 */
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

  /** Answers the three loads the screen fires on creation, then renders. */
  function load(overrides: Record<string, unknown> = {}): void {
    fixture.detectChanges();

    http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);
    http.expectOne((r) => r.url === `${api}/api/venues`).flush({
      items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0,
      hasPrevious: false, hasNext: false,
    });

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
          imageUrl: null,
          ...overrides,
        },
      ],
      page: 1, pageSize: 20, totalCount: 1, totalPages: 1,
      hasPrevious: false, hasNext: false,
    });

    fixture.detectChanges();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  it('lists what the API returned', () => {
    load();

    expect(text()).toContain('Istanbul Angular Summit');
    expect(text()).toContain('Main Auditorium');
  });

  it('translates the category on the card, so it agrees with the tile that led here', async () => {
    // ADR-0208. The discovery panel says Sinema; the card it opens said Cinema until this.
    load();

    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Sinema');
    expect(text()).not.toContain('Cinema');
  });

  it('shows an Admin-added category exactly as it was typed', () => {
    load({ categoryName: 'Yoga on the roof', categorySlug: null });

    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('Yoga on the roof');
  });

  it('shows what a ticket costs on the card', () => {
    // The card is where a participant chooses, so the price has to be on it - the price was
    // settable from the form and readable nowhere before this.
    load({ price: 250 });

    expect(text()).toContain('250.00 ₺');
  });

  it('says free on the card rather than a formatted zero', () => {
    load({ price: 0 });

    expect(text()).toContain('Free');
    expect(text()).not.toContain('₺');
  });

  it('gives the card the same price the detail will', () => {
    // The card and the detail are one click apart and read the same helper, so this pins the
    // agreement rather than the format: two implementations would drift, as the category
    // label did between the tile and the card.
    load({ price: 1234.5 });

    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('1.234,50 ₺');
  });

  it('translates free on the card too', async () => {
    load({ price: 0 });

    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text(), '"Free" survived the switch to Turkish').not.toContain('Free');
    expect(text()).toContain('Ücretsiz');
  });
});
