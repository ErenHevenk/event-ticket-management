import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { Location } from '@angular/common';
import { provideLocationMocks } from '@angular/common/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService } from '../../core/auth/auth.service';
import { UserRole } from '../../core/auth/user-role';
import { routes } from '../../app.routes';

/**
 * The two redirects `authGuard` and `requireRole` promise, proven against the real route
 * table rather than against the guard functions in isolation - a guard that unit-tests green
 * but is wired to the wrong route, or a route missing the guard entirely, would pass a test
 * that only calls the function directly. See PR #12 review.
 */
describe('the auth-guarded routes', () => {
  let harness: RouterTestingHarness;
  let http: HttpTestingController;
  let location: Location;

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
    location = TestBed.inject(Location);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => {
    localStorage.clear();
  });

  afterEach(() => http.verify());

  function signInAs(role: UserRole): void {
    TestBed.inject(AuthService).setAccessToken(fakeToken(role));
  }

  it('sends an anonymous visitor to sign-in instead of the profile page', async () => {
    await harness.navigateByUrl('/profile');

    expect(location.path()).toBe('/sign-in');
  });

  it('sends a signed-in visitor with the wrong role to access-denied', async () => {
    signInAs('Participant');

    await harness.navigateByUrl('/organizer/events');

    expect(location.path()).toBe('/access-denied');
  });

  it('sends an anonymous visitor straight to sign-in, not access-denied, on a role-guarded route', async () => {
    // requireRole checks "signed in" before "right role" - an anonymous visitor is missing
    // credentials, not missing a role, and the message on /access-denied would be wrong for
    // them.
    await harness.navigateByUrl('/organizer/events');

    expect(location.path()).toBe('/sign-in');
  });

  it('lets a signed-in visitor reach the profile page', async () => {
    signInAs('Participant');

    await harness.navigateByUrl('/profile');
    http.expectOne((r) => r.url.endsWith('/api/auth/me')).flush({
      id: 'user-1',
      name: 'Pat Participant',
      email: 'pat@eventticket.local',
      role: 'Participant',
      createdDate: '2026-01-15T00:00:00Z',
    });
    harness.detectChanges();

    expect(location.path()).toBe('/profile');
  });

  it('lets the matching role reach an organizer-only route', async () => {
    signInAs('Organizer');

    await harness.navigateByUrl('/organizer/events');
    http.expectOne((r) => r.url.endsWith('/api/events/mine')).flush(emptyPage());
    harness.detectChanges();

    expect(location.path()).toBe('/organizer/events');
  });

  it('draws the not-found page for a URL nothing else matches, rather than a blank screen', async () => {
    await harness.navigateByUrl('/this-page-does-not-exist');

    expect(harness.routeNativeElement?.textContent).toContain('Page not found');
  });
});

/**
 * A token the AuthService will accept. It reads the claims without verifying the signature -
 * verification is the API's job - so an unsigned one is enough to decide what to render.
 */
function fakeToken(role: UserRole): string {
  const payload = {
    sub: 'user-1',
    name: 'Pat Participant',
    email: 'pat@eventticket.local',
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
