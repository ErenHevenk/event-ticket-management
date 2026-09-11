import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../../environments/environment';
import { EventListItem } from '../../events/events.models';
import {
  CoverShowcase,
  SHOWCASE_CAP,
  SHOWCASE_INTERVAL_MS,
  coverUrlFor,
} from './cover-showcase';

const EVENTS_URL = `${environment.apiBaseUrl}/api/events`;

function event(overrides: Partial<EventListItem> = {}): EventListItem {
  return {
    id: 'event-1',
    title: 'Jazz Night',
    categoryId: 'category-1',
    categoryName: 'Concert',
    categorySlug: 'concert',
    venueId: 'venue-1',
    venueName: 'Main Auditorium',
    startDate: '2026-10-15T18:00:00Z',
    endDate: '2026-10-15T22:00:00Z',
    registrationStartDate: '2026-09-15T00:00:00Z',
    registrationEndDate: '2026-10-15T18:00:00Z',
    capacity: 100,
    price: 0,
    status: 'Published',
    rejectionReason: null,
    coverImageUrl: 'https://images.example/jazz.jpg',
    posterImageUrl: 'https://images.example/jazz-poster.jpg',
    ...overrides,
  };
}

function page(items: EventListItem[]) {
  return {
    items,
    page: 1,
    pageSize: SHOWCASE_CAP,
    totalCount: items.length,
    totalPages: 1,
    hasPrevious: false,
    hasNext: false,
  };
}

function stubMatchMedia(reduced: boolean): void {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: reduced && query.includes('prefers-reduced-motion'),
    media: query,
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
    addListener: () => undefined,
    removeListener: () => undefined,
    dispatchEvent: () => true,
    onchange: null,
  }));
}

describe('coverUrlFor', () => {
  it('reads coverImageUrl - required on the wire now (#203, ADR-0212)', () => {
    expect(coverUrlFor(event({ coverImageUrl: 'https://images.example/cover.jpg' }))).toBe(
      'https://images.example/cover.jpg',
    );
  });

  it('treats a blank cover as no photograph, not an empty slide', () => {
    // The type says this cannot happen - every event has one - but the type is a promise
    // from the server, not a guarantee the browser can lean on. Same defence as before #203
    // made the field required, kept for the same reason.
    expect(coverUrlFor(event({ coverImageUrl: '   ' }))).toBeNull();
  });
});

describe('CoverShowcase', () => {
  let fixture: ComponentFixture<CoverShowcase>;
  let http: HttpTestingController;

  beforeEach(async () => {
    stubMatchMedia(false);
    await TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CoverShowcase);
  });

  afterEach(() => {
    vi.useRealTimers();
    fixture.destroy();
    http.verify();
  });

  function flush(items: EventListItem[]): void {
    const request = http.expectOne((req) => req.url === EVENTS_URL);
    expect(request.request.params.get('timeframe')).toBe('Upcoming');
    expect(request.request.params.get('status')).toBe('Published');
    expect(request.request.params.get('pageSize')).toBe(String(SHOWCASE_CAP));
    request.flush(page(items));
    fixture.detectChanges();
  }

  it('asks GET /api/events for the eight soonest published upcoming events', () => {
    flush([]);
    expect(fixture.nativeElement.querySelector('.cover-showcase')).toBeNull();
  });

  it('renders nothing when the catalogue is empty', () => {
    flush([]);
    expect(fixture.nativeElement.textContent.trim()).toBe('');
  });

  it('does not rotate a single cover against itself', () => {
    vi.useFakeTimers();
    flush([event()]);

    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('Jazz Night');
    expect(fixture.nativeElement.querySelector('.cover-showcase__nav')).toBeNull();

    vi.advanceTimersByTime(SHOWCASE_INTERVAL_MS * 3);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('Jazz Night');
  });

  it('advances every five seconds and wraps round', () => {
    vi.useFakeTimers();
    flush([
      event({ id: 'a', title: 'First' }),
      event({ id: 'b', title: 'Second', coverImageUrl: 'https://images.example/second.jpg' }),
    ]);

    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('First');
    vi.advanceTimersByTime(SHOWCASE_INTERVAL_MS);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('Second');
    vi.advanceTimersByTime(SHOWCASE_INTERVAL_MS);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('First');
  });

  it('stops advancing while hovered', () => {
    vi.useFakeTimers();
    flush([
      event({ id: 'a', title: 'First' }),
      event({ id: 'b', title: 'Second', coverImageUrl: 'https://images.example/second.jpg' }),
    ]);

    fixture.nativeElement.querySelector('.cover-showcase')!.dispatchEvent(new Event('mouseenter'));
    fixture.detectChanges();
    vi.advanceTimersByTime(SHOWCASE_INTERVAL_MS * 2);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('First');
  });

  it('does not auto-advance when the reader prefers reduced motion', async () => {
    fixture.destroy();
    TestBed.resetTestingModule();
    stubMatchMedia(true);

    await TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CoverShowcase);
    vi.useFakeTimers();

    flush([
      event({ id: 'a', title: 'First' }),
      event({ id: 'b', title: 'Second', coverImageUrl: 'https://images.example/second.jpg' }),
    ]);

    expect(fixture.nativeElement.querySelector('.cover-showcase__nav')).not.toBeNull();
    vi.advanceTimersByTime(SHOWCASE_INTERVAL_MS * 2);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('First');
  });

  it('the whole slide is a real link to the event', () => {
    flush([event({ id: 'jazz-1', title: 'Jazz Night' })]);
    const link = fixture.nativeElement.querySelector('.cover-showcase__slide') as HTMLAnchorElement | null;
    expect(link?.getAttribute('href')).toContain('/events/jazz-1');
  });

  it('skips an event with no photograph rather than painting an empty slide', () => {
    flush([
      event({ id: 'bare', title: 'No photo', coverImageUrl: '   ' }),
      event({ id: 'shown', title: 'Has photo' }),
    ]);

    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('Has photo');
    expect(fixture.nativeElement.querySelector('.cover-showcase__nav')).toBeNull();
  });

  it('clears the interval when the component is destroyed', () => {
    vi.useFakeTimers();
    flush([
      event({ id: 'a', title: 'First' }),
      event({ id: 'b', title: 'Second', coverImageUrl: 'https://images.example/second.jpg' }),
    ]);

    fixture.destroy();
    vi.advanceTimersByTime(SHOWCASE_INTERVAL_MS * 2);
  });
});
