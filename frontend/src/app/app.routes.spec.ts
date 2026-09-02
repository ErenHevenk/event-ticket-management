import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { provideLocationMocks } from '@angular/common/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService } from './core/auth/auth.service';
import { UserRole } from './core/auth/user-role';
import { environment } from '../environments/environment';
import { routes } from './app.routes';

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

    expect(text()).not.toContain('My events');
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
    imageUrl: null,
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
    status: 'Draft',
    createdDate: '2026-09-01T00:00:00Z',
  };
}
