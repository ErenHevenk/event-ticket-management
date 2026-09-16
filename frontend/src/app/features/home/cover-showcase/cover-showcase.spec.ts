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
  CoverShowcaseCache,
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
  // The two URLs differ, so painting the poster in the banner shows up as a wrong value
  // rather than passing on an equal one - the same pin #210 put on the ticket.
  it('paints the cover, never the poster', () => {
    expect(
      coverUrlFor(
        event({
          coverImageUrl: 'https://images.example/cover.jpg',
          posterImageUrl: 'https://images.example/poster.jpg',
        }),
      ),
    ).toBe('https://images.example/cover.jpg');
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
    TestBed.inject(CoverShowcaseCache).clear();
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
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase--placeholder')).not.toBeNull();

    flush([]);
    expect(fixture.nativeElement.querySelector('.cover-showcase')).toBeNull();
    expect(fixture.nativeElement.querySelector('.cover-showcase--placeholder')).toBeNull();
  });

  it('reserves cover space while the catalogue is loading', () => {
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase--placeholder')).not.toBeNull();
    flush([]);
  });

  it('renders nothing when the catalogue is empty', () => {
    flush([]);
    expect(fixture.nativeElement.textContent.trim()).toBe('');
  });

  it('does not rotate a single cover against itself', () => {
    vi.useFakeTimers();
    flush([event()]);

    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('Jazz Night');
    expect(fixture.nativeElement.querySelector('.cover-showcase__edge')).toBeNull();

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

    expect(fixture.nativeElement.querySelector('.cover-showcase__edge')).not.toBeNull();
    vi.advanceTimersByTime(SHOWCASE_INTERVAL_MS * 2);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('First');
  });

  it('pressing the right edge of the photo advances to the next slide', () => {
    flush([
      event({ id: 'a', title: 'First' }),
      event({ id: 'b', title: 'Second', coverImageUrl: 'https://images.example/second.jpg' }),
    ]);

    fixture.nativeElement.querySelector('.cover-showcase__edge--next')!.dispatchEvent(new Event('click'));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('Second');
  });

  it('pressing the left edge of the photo goes back, wrapping to the last slide', () => {
    flush([
      event({ id: 'a', title: 'First' }),
      event({ id: 'b', title: 'Second', coverImageUrl: 'https://images.example/second.jpg' }),
    ]);

    fixture.nativeElement.querySelector('.cover-showcase__edge--prev')!.dispatchEvent(new Event('click'));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain('Second');
  });

  it('the edge buttons sit beside the slide link, not inside it - a button cannot nest in an anchor', () => {
    flush([
      event({ id: 'a', title: 'First' }),
      event({ id: 'b', title: 'Second', coverImageUrl: 'https://images.example/second.jpg' }),
    ]);

    const link = fixture.nativeElement.querySelector('.cover-showcase__slide') as HTMLAnchorElement;
    expect(link.querySelector('.cover-showcase__edge')).toBeNull();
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
    expect(fixture.nativeElement.querySelector('.cover-showcase__edge')).toBeNull();
  });

  it('paints the last covers immediately when the front door remounts', () => {
    flush([event({ id: 'jazz-1', title: 'Jazz Night' })]);
    fixture.destroy();

    fixture = TestBed.createComponent(CoverShowcase);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.cover-showcase__title')?.textContent).toContain(
      'Jazz Night',
    );
    expect(fixture.nativeElement.querySelector('.cover-showcase--placeholder')).toBeNull();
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
