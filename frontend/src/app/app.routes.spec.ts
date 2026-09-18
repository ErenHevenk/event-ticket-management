import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { provideLocationMocks } from '@angular/common/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';
import { UserRole } from './core/auth/user-role';
import { environment } from '../environments/environment';

/**
 * These routes are lazy and guarded, and every one of them binds its inputs from the route.
 * That combination has one silent failure: withComponentInputBinding sets every input the
 * route has no value for to undefined, which overwrites the component's own defaults. A
 * route that does this still compiles, still resolves and still mounts its component - it
 * just renders nothing useful. Nothing but mounting the route and looking at the result
 * catches it, which is what these tests do.
 */

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';

/** Node 22+ isolate workers have no localStorage unless a file is passed; jsdom usually does. */
function ensureLocalStorage(): void {
  if (typeof globalThis.localStorage === 'undefined' || !globalThis.localStorage) {
    const store = new Map<string, string>();
    vi.stubGlobal('localStorage', {
      get length() {
        return store.size;
      },
      clear: () => store.clear(),
      getItem: (key: string) => store.get(key) ?? null,
      key: (index: number) => [...store.keys()][index] ?? null,
      removeItem: (key: string) => {
        store.delete(key);
      },
      setItem: (key: string, value: string) => {
        store.set(key, value);
      },
    });
  } else {
    globalThis.localStorage.clear();
  }
}

/** A token good enough for AuthService, which reads the claims without verifying them. */
function tokenFor(role: UserRole): string {
  const payload = {
    sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
    name: 'Test User',
    email: 'test@eventticket.local',
    role,
    exp: Math.floor(Date.now() / 1000) + 3600,
  };

  return 'header.' + btoa(JSON.stringify(payload)) + '.signature';
}

async function navigateAs(role: UserRole, url: string) {
  const harness = await RouterTestingHarness.create();
  TestBed.inject(AuthService).setAccessToken(tokenFor(role));
  await harness.navigateByUrl(url);

  return harness;
}

describe('the feedback and assist routes', () => {
  beforeEach(() => {
    ensureLocalStorage();

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideRouter(routes, withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
  });

  describe('the participant feedback route', () => {
    it('offers the form rather than a blank note', async () => {
      const harness = await navigateAs('Participant', `/events/${EVENT_ID}/feedback`);
      const element = harness.routeNativeElement!;

      expect(element.querySelector('form')).not.toBeNull();
      expect(element.querySelectorAll('button.star--button')).toHaveLength(5);
      expect(element.querySelector('textarea#feedback-comment')).not.toBeNull();
      expect(element.querySelector('button[type=submit]')).not.toBeNull();
    });

    it('renders no unavailable note at all, blank or otherwise', async () => {
      // The bug this guards against rendered <p class="note"></p> and nothing else: the
      // form was suppressed and the reason for suppressing it was empty too.
      const harness = await navigateAs('Participant', `/events/${EVENT_ID}/feedback`);

      // The public-review notice is not an unavailable note: it appears with the form, not
      // instead of it (ADR-0509 §3), so it is excluded rather than allowed to pass for one.
      expect(harness.routeNativeElement!.querySelector('.note:not(.note--public)')).toBeNull();
    });

    it('sends a signed-out visitor to the sign-in screen', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl(`/events/${EVENT_ID}/feedback`);

      // The sign-in screen has its own <form> now that #12 has landed, so a bare form check
      // would pass whether the redirect happened or not - it is the feedback form
      // specifically that must be gone.
      expect(TestBed.inject(AuthService).isSignedIn()).toBe(false);
      expect(harness.routeNativeElement!.querySelector('textarea#feedback-comment')).toBeNull();
    });
  });

  describe('the organizer feedback route', () => {
    it('renders the average, the distribution and the comments', async () => {
      const harness = await navigateAs('Organizer', `/organizer/events/${EVENT_ID}/feedback`);
      const http = TestBed.inject(HttpTestingController);

      http.expectOne((request) => request.url.endsWith('/feedback/summary')).flush({
        eventId: EVENT_ID,
        totalCount: 2,
        averageRating: 4.5,
        ratingDistribution: { '1': 0, '2': 0, '3': 0, '4': 1, '5': 1 },
      });

      http.expectOne((request) => request.url.endsWith('/feedback')).flush({
        items: [
          {
            id: '0199a1b2-c3d4-7e5f-8a9b-000000000101',
            eventId: EVENT_ID,
            userId: '0199a1b2-c3d4-7e5f-8a9b-000000000002',
            userName: 'Robin Participant',
            rating: 5,
            comment: 'Worth the afternoon.',
            createdDate: '2026-08-24T08:00:00+00:00',
          },
        ],
        page: 1,
        pageSize: 10,
        totalCount: 2,
        totalPages: 1,
        hasPrevious: false,
        hasNext: false,
      });

      await harness.fixture.whenStable();
      harness.detectChanges();

      const text = harness.routeNativeElement!.textContent ?? '';
      expect(text).toContain('4.5');
      expect(text).toContain('Robin Participant');
      expect(text).toContain('Worth the afternoon.');
    });

    it('keeps a participant out', async () => {
      const harness = await navigateAs('Participant', `/organizer/events/${EVENT_ID}/feedback`);

      expect(harness.routeNativeElement!.querySelector('.overview')).toBeNull();
    });
  });

  describe('the shared routes', () => {
    it('keeps a signed-out visitor at the root, and shows the events themselves', async () => {
      // This asserted the opposite until #160: the root carried authGuard, so the front door
      // was the sign-in screen. The lead's ask was that browsing comes first and signing in is
      // required at the point somebody wants a ticket.
      //
      // #196 went a step further: the root is the shop window. The cover showcase is what
      // a visitor sees first; the catalogue below waits for those photographs and does not
      // wear the /events title, so the two screens stay distinct.
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/');

      expect(TestBed.inject(Router).url.split('?')[0]).toBe('/');
      expect(harness.routeNativeElement!.querySelector('app-cover-showcase')).not.toBeNull();
      expect(harness.routeNativeElement!.querySelector('.events__hero')).toBeNull();
    });

    it('offers a signed-out visitor only what they can actually reach', async () => {
      // The control for the test above. "It renders the events link" would also pass on a page
      // that offered everything to everybody, which is the opposite failure and a worse one -
      // a cart and a ticket list that bounce the moment they are clicked.
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/');
      const element = harness.routeNativeElement!;

      expect(element.querySelector('a[href="/tickets/mine"]')).toBeNull();
      expect(element.querySelector('a[href="/cart"]')).toBeNull();
      expect(element.querySelector('a[href="/check-in"]')).toBeNull();
      expect(element.querySelector('a[href="/admin/approvals"]')).toBeNull();
    });

    it('shows a signed-out visitor the events, not a greeting for a session they do not have', async () => {
      // #196 dropped the bespoke greeting this used to check for ("What is on" / a page-body
      // sign-in link): the root is the events page now, and reads the same for everyone who
      // opens it. What still matters, and is still worth a regression guard, is that nothing
      // here claims a session that does not exist - "sign in" itself is one tap away, in the
      // header this harness does not mount.
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/');
      const text = harness.routeNativeElement!.textContent ?? '';

      expect(text).not.toContain('Welcome back');
      expect(text).not.toContain('Signed in as');
      expect(harness.routeNativeElement!.querySelector('app-cover-showcase')).not.toBeNull();
      expect(harness.routeNativeElement!.querySelector('.events__hero')).toBeNull();
    });

    it('sends a signed-in visitor at the root somewhere they can actually use', async () => {
      // The root used to redirect to sign-in unconditionally, and the sign-in screen
      // navigates here when it succeeds - so signing in put you straight back where you
      // started, with no error and nothing to explain it.
      const harness = await navigateAs('Participant', '/');

      expect(TestBed.inject(Router).url).not.toBe('/sign-in');
    });

    it('lands staff on the home showcase and catalogue, not a role-specific redirect', async () => {
      // It used to redirect to the event list, which is the right screen for a participant
      // browsing and the wrong one for staff at a door. Role destinations live in the header
      // nav now; the home body is the same showcase plus catalogue for every signed-in role.
      const harness = await navigateAs('Staff', '/');
      const element = harness.routeNativeElement!;

      expect(element.querySelector('app-cover-showcase')).not.toBeNull();
      expect(element.querySelector('.events__hero')).toBeNull();
      expect(element.querySelector('a[href="/check-in"]')).toBeNull();
      expect(element.querySelector('a[href="/tickets/mine"]')).toBeNull();
    });

    it('shows the showcase and catalogue for a participant', async () => {
      const harness = await navigateAs('Participant', '/');
      const element = harness.routeNativeElement!;

      expect(element.querySelector('a[href="/tickets/mine"]')).toBeNull();
      expect(element.querySelector('a[href="/check-in"]')).toBeNull();
      expect(element.querySelector('app-cover-showcase')).not.toBeNull();
      expect(element.querySelector('.events__hero')).toBeNull();
    });

    it('lands an admin on the same home showcase and catalogue', async () => {
      const harness = await navigateAs('Admin', '/');
      const element = harness.routeNativeElement!;

      expect(element.querySelector('app-cover-showcase')).not.toBeNull();
      expect(element.querySelector('a[href="/admin/approvals"]')).toBeNull();
    });

    it('says so for a URL that matches nothing', async () => {
      const harness = await navigateAs('Participant', '/no-such-screen');

      // Without a catch-all this rendered an empty outlet: nothing on screen, nothing in
      // the console, indistinguishable from a screen that failed to load.
      expect(harness.routeNativeElement!.textContent).toContain('Page not found');
    });
  });

  describe('the description assistant', () => {
    it('sits in the real event form now, not on a stand-in page', async () => {
      // It used to have a page of its own at /organizer/description-assistant, which existed
      // only because the event form did not. That page is gone; this is what replaced it.
      const harness = await navigateAs('Organizer', '/organizer/events/new');
      const element = harness.routeNativeElement!;

      expect(element.querySelector('app-ai-description-assistant')).not.toBeNull();
      expect(element.querySelector('input#targetAudience')).not.toBeNull();
      expect(element.querySelector('input#notes')).not.toBeNull();
      expect(element.querySelector('textarea#description')).not.toBeNull();
    });

    it('has no route of its own any more', async () => {
      const harness = await navigateAs('Organizer', '/organizer/description-assistant');

      expect(harness.routeNativeElement!.textContent).toContain('Page not found');
    });
  });
});

/**
 * Navigating to each event route and looking at what came out.
 *
 * `docs/TEAM_SYNC.md` asks for this rather than for a test that the component mounted,
 * because the failure ADR-0500 records is a component that mounts perfectly and draws the
 * wrong thing. A route resolves, the guard passes, the build is clean, the console is silent,
 * and the screen is still wrong. The only assertion that catches that is one about the DOM.
 */
describe('the event routes', () => {
  const api = environment.apiBaseUrl;

  let harness: RouterTestingHarness;
  let http: HttpTestingController;

  beforeEach(async () => {
    ensureLocalStorage();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        provideLocationMocks(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => {
    // signInAs() writes a token straight to localStorage; without clearing it, whichever
    // spec file runs next inherits a signed-in session regardless of what it sets up itself.
    localStorage.clear();
  });

  afterEach(() => http.verify());

  function signInAs(role: UserRole): void {
    TestBed.inject(AuthService).setAccessToken(fakeToken(role));
  }

  function text(): string {
    return harness.routeNativeElement?.textContent ?? '';
  }

  /** Answers whatever the screen asked for on arrival, so the harness can settle. */
  function flushList(url: string, body: object): void {
    http.expectOne((r) => r.url === url).flush(body);
    harness.detectChanges();
  }

  it('/events draws the public list', async () => {
    signInAs('Participant');
    await harness.navigateByUrl('/events');

    http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);
    http.expectOne((r) => r.url === `${api}/api/events/cities`).flush([]);
    flushList(`${api}/api/events`, emptyPage());

    expect(text()).toContain('Events');
    expect(text()).toContain('No events match');
  });

  it('/events/:id draws that event, with the id the route carried', async () => {
    signInAs('Participant');
    await harness.navigateByUrl('/events/event-42');

    const request = http.expectOne(`${api}/api/events/event-42`);
    request.flush(eventDetail());
    harness.detectChanges();

    // A signed-in participant also gets the heart (#106), which fetches the caller's
    // favourites the moment it mounts - a request this route has no other reason to expect.
    http.expectOne((r) => r.url === `${api}/api/favourites/mine`).flush([]);
    harness.detectChanges();

    // And the page now ends with the reviews (#199), which read their own public endpoint.
    http.expectOne((r) => r.url === `${api}/api/events/event-42/feedback/public`).flush({
      eventId: 'event-42',
      totalCount: 0,
      averageRating: 0,
      ratingDistribution: { '1': 0, '2': 0, '3': 0, '4': 0, '5': 0 },
      comments: {
        items: [],
        page: 1,
        pageSize: 5,
        totalCount: 0,
        totalPages: 0,
        hasPrevious: false,
        hasNext: false,
      },
    });
    harness.detectChanges();

    expect(text()).toContain('Istanbul Angular Summit');
    expect(text()).toContain('Main Auditorium');
  });

  it('/organizer/events draws the organizer grid', async () => {
    signInAs('Organizer');
    await harness.navigateByUrl('/organizer/events');

    flushList(`${api}/api/events/mine`, emptyPage());

    expect(text()).toContain('My events');
    expect(text()).toContain('not created an event yet');
  });

  it('/admin/approvals draws the queue', async () => {
    signInAs('Admin');
    await harness.navigateByUrl('/admin/approvals');

    flushList(`${api}/api/events/pending-approval`, emptyPage());

    expect(text()).toContain('Approvals');
    expect(text()).toContain('Nothing is waiting');
  });

  // --- the two that ADR-0500 is about --------------------------------------------------

  it('/organizer/events/new draws an empty form that knows it is creating', async () => {
    // The route supplies no id. If the form were routed directly, the router would assign
    // undefined to every input it has no parameter for; the page component is what keeps
    // that away from the form. What proves it is the button text, not the mount.
    signInAs('Organizer');
    await harness.navigateByUrl('/organizer/events/new');

    http.expectOne((r) => r.url === `${api}/api/venues`).flush(emptyPage());
    http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);
    harness.detectChanges();

    expect(text()).toContain('New event');
    expect(text()).toContain('Save as draft');
    expect(text()).not.toContain('Edit event');
  });

  it('/organizer/events/:id/edit loads that event and knows it is editing', async () => {
    signInAs('Organizer');
    await harness.navigateByUrl('/organizer/events/event-42/edit');

    http.expectOne((r) => r.url === `${api}/api/venues`).flush(emptyPage());
    http.expectOne((r) => r.url === `${api}/api/categories`).flush([]);

    // The id reached the form through the page component, or this request never happens.
    http.expectOne(`${api}/api/events/event-42`).flush(eventDetail());
    harness.detectChanges();

    expect(text()).toContain('Edit event');
    expect(text()).not.toContain('Save as draft');
  });

  // --- the guard ------------------------------------------------------------------------

  it('keeps a participant out of the organizer screens', async () => {
    signInAs('Participant');
    await harness.navigateByUrl('/organizer/events');

    // role.guard denies a Participant here and sends them to /access-denied, which #12
    // landed - no HTTP calls happen on the way there, unlike the events list this used to
    // fall back to before that route existed.
    expect(text()).not.toContain('My events');
    expect(text()).toContain('Access denied');
    http.expectNone((r) => r.url === `${api}/api/categories`);
  });

  it('keeps an organizer out of the approval queue', async () => {
    signInAs('Organizer');
    await harness.navigateByUrl('/admin/approvals');

    expect(text()).not.toContain('Nothing is waiting');
    expect(text()).toContain('Access denied');
    http.expectNone((r) => r.url === `${api}/api/events/pending-approval`);
  });
});

/**
 * A token the AuthService will accept. It reads the claims without verifying the signature -
 * verification is the API's job - so an unsigned one is enough to decide what to render.
 */
function fakeToken(role: UserRole): string {
  const payload = {
    sub: 'user-1',
    name: 'Olivia Organizer',
    email: 'organizer@eventticket.local',
    role,
    exp: Math.floor(Date.now() / 1000) + 3600,
  };

  const encode = (value: object) =>
    btoa(JSON.stringify(value)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode(payload)}.signature`;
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

function eventDetail() {
  return {
    id: 'event-42',
    title: 'Istanbul Angular Summit',
    description: 'A day of talks.',
    coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
    posterImageUrl: 'https://cdn.example.com/events/poster.jpg',
    organizerId: 'user-1',
    organizerName: 'Olivia Organizer',
    categoryId: 'category-1',
    categoryName: 'Software',
    venueId: 'venue-1',
    venueName: 'Main Auditorium',
    venueAddress: 'Teknopark Istanbul',
    venueCapacity: 250,
    startDate: '2026-10-15T10:00:00Z',
    endDate: '2026-10-15T14:00:00Z',
    registrationStartDate: '2026-09-15T00:00:00Z',
    registrationEndDate: '2026-10-15T10:00:00Z',
    capacity: 100,
    price: 0,
    status: 'Draft',
    requiredAttendeeFields: ['FirstName', 'Surname', 'Gender'],
    createdDate: '2026-09-01T00:00:00Z',
  };
}
