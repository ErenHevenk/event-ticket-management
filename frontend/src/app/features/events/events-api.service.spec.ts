import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { EventsApiService } from './events-api.service';

/**
 * What this service actually puts on the wire.
 *
 * The parameter names here are the contract in docs/API_CONTRACTS.md. A typo in one of them
 * does not fail a build and does not fail a page - the API simply ignores the parameter and
 * answers with an unfiltered list, which looks like a working screen returning wrong data.
 * That is the failure these tests exist to catch.
 */
describe('EventsApiService', () => {
  const base = `${environment.apiBaseUrl}/api/events`;

  let service: EventsApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    service = TestBed.inject(EventsApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('list', () => {
    it('always sends a page and a page size', () => {
      service.list().subscribe();

      const request = http.expectOne((r) => r.url === base);

      expect(request.request.params.get('page')).toBe('1');
      expect(request.request.params.get('pageSize')).toBe('12');
      request.flush(emptyPage());
    });

    it('sends only the filters that were given', () => {
      // An empty filter must not travel as an empty string: `?search=` is not the same
      // request as no search at all.
      service.list({ search: 'angular', categoryId: null, venueId: null }).subscribe();

      const request = http.expectOne((r) => r.url === base);

      expect(request.request.params.get('search')).toBe('angular');
      expect(request.request.params.has('categoryId')).toBe(false);
      expect(request.request.params.has('venueId')).toBe(false);
      expect(request.request.params.has('status')).toBe(false);
      request.flush(emptyPage());
    });

    it('spells every filter the way the contract does', () => {
      service
        .list({
          search: 'summit',
          categoryId: 'category-1',
          venueId: 'venue-1',
          status: 'Published',
          startingFrom: '2026-10-01T00:00:00Z',
          startingBefore: '2026-10-31T00:00:00Z',
          minPrice: 50,
          maxPrice: 200,
          timeframe: 'Upcoming',
          page: 3,
          pageSize: 25,
        })
        .subscribe();

      const request = http.expectOne((r) => r.url === base);
      const params = request.request.params;

      expect(params.get('search')).toBe('summit');
      expect(params.get('categoryId')).toBe('category-1');
      expect(params.get('venueId')).toBe('venue-1');
      expect(params.get('status')).toBe('Published');
      expect(params.get('startingFrom')).toBe('2026-10-01T00:00:00Z');
      expect(params.get('startingBefore')).toBe('2026-10-31T00:00:00Z');
      expect(params.get('minPrice')).toBe('50');
      expect(params.get('maxPrice')).toBe('200');
      expect(params.get('timeframe')).toBe('Upcoming');
      expect(params.get('page')).toBe('3');
      expect(params.get('pageSize')).toBe('25');
      request.flush(emptyPage());
    });

    it('sends a maximum price of zero, which is how somebody asks for free events', () => {
      // Its own case because zero is falsy, and this is the one bound people will actually
      // reach for. A refactor that adds parameters with `if (value)` keeps every test above
      // green and silently drops this one - and the screen then reads "no free events" while
      // showing an unfiltered list.
      service.list({ maxPrice: 0 }).subscribe();

      const request = http.expectOne((r) => r.url === base);

      expect(request.request.params.get('maxPrice')).toBe('0');
      request.flush(emptyPage());
    });

    it('leaves the price bounds and the timeframe out when they are absent', () => {
      // Null is not zero. `?maxPrice=` would be a bound the API has to reject rather than no
      // bound at all.
      service.list({ minPrice: null, maxPrice: null, timeframe: null }).subscribe();

      const request = http.expectOne((r) => r.url === base);

      expect(request.request.params.has('minPrice')).toBe(false);
      expect(request.request.params.has('maxPrice')).toBe(false);
      expect(request.request.params.has('timeframe')).toBe(false);
      request.flush(emptyPage());
    });
  });

  describe('mine', () => {
    it('asks the organizer route and passes no organizer id', () => {
      // The organizer comes from the token. An id in the query would be something to tamper
      // with, so there must not be one.
      service.mine('summit', 'Draft').subscribe();

      const request = http.expectOne((r) => r.url === `${base}/mine`);

      expect(request.request.params.get('search')).toBe('summit');
      expect(request.request.params.get('status')).toBe('Draft');
      expect(request.request.params.has('organizerId')).toBe(false);
      request.flush(emptyPage());
    });
  });

  describe('venueSchedule', () => {
    it('asks for one venue over one window, in a single page', () => {
      // The form compares the whole window client-side, so it must not arrive paged into
      // twelve rows and quietly miss the thirteenth.
      service
        .venueSchedule('venue-1', '2026-10-14T00:00:00Z', '2026-10-16T00:00:00Z')
        .subscribe();

      const request = http.expectOne((r) => r.url === base);
      const params = request.request.params;

      expect(params.get('venueId')).toBe('venue-1');
      expect(params.get('startingFrom')).toBe('2026-10-14T00:00:00Z');
      expect(params.get('startingBefore')).toBe('2026-10-16T00:00:00Z');
      expect(params.get('pageSize')).toBe('100');
      request.flush(emptyPage());
    });
  });

  describe('the lifecycle actions', () => {
    it.each([
      ['submit-for-approval', () => service.submitForApproval('event-1')],
      ['close-registration', () => service.closeRegistration('event-1')],
      ['complete', () => service.complete('event-1')],
      ['cancel', () => service.cancel('event-1')],
      ['approve', () => service.approve('event-1')],
    ])('%s posts to its own route', (suffix, call) => {
      call().subscribe();

      const request = http.expectOne(`${base}/event-1/${suffix}`);

      expect(request.request.method).toBe('POST');
      // The route says everything; the body carries nothing to disagree with it.
      expect(request.request.body).toEqual({});
      request.flush({});
    });

    it('sends the reason with a rejection, and nothing else', () => {
      service.reject('event-1', 'The room is too small for this.').subscribe();

      const request = http.expectOne(`${base}/event-1/reject`);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ reason: 'The room is too small for this.' });
      request.flush({});
    });
  });

  describe('pendingApproval', () => {
    it('asks the queue route and always sends a page', () => {
      service.pendingApproval().subscribe();

      const request = http.expectOne((r) => r.url === `${base}/pending-approval`);

      expect(request.request.params.get('page')).toBe('1');
      expect(request.request.params.get('pageSize')).toBe('12');
      request.flush(emptyPage());
    });
  });

  describe('byId', () => {
    it('asks for the event and nothing else', () => {
      service.byId('event-1').subscribe();

      const request = http.expectOne(`${base}/event-1`);

      expect(request.request.method).toBe('GET');
      request.flush({});
    });
  });
});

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
