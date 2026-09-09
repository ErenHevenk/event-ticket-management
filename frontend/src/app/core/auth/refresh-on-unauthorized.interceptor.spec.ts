import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { MockInstance, afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';
import { authInterceptor } from './auth.interceptor';
import { refreshOnUnauthorizedInterceptor } from './refresh-on-unauthorized.interceptor';

/**
 * #160: a signed-out visitor could not browse anything, and the route table was not why.
 *
 * The application shell fetches the venue list on every page load. For somebody with no
 * account that request answers 401, and this interceptor turned that into a sign-out and a
 * redirect - throwing away a public page whose own data had already loaded. Proven off the
 * wire before the fix: `/events` signed out made four calls, three of them 200, and still
 * ended on `/sign-in`.
 *
 * The distinction is whether the request carried a session, not whether the answer was 401.
 */
describe('refreshOnUnauthorizedInterceptor', () => {
  const VENUES = `${environment.apiBaseUrl}/api/venues`;

  let http: HttpClient;
  let backend: HttpTestingController;
  let navigate: MockInstance;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor, refreshOnUnauthorizedInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);

    // Spying rather than navigating for real: the assertion is "was a redirect attempted",
    // and a real navigation would also need the whole route table present in order to fail.
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => {
    backend.verify();
    localStorage.clear();
  });

  /** A token good enough for AuthService, which reads the claims without verifying them. */
  function signIn(): void {
    const payload = {
      sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
      name: 'Pat Participant',
      email: 'pat@eventticket.local',
      role: 'Participant',
      exp: Math.floor(Date.now() / 1000) + 3600,
    };

    TestBed.inject(AuthService).setAccessToken(
      'header.' + btoa(JSON.stringify(payload)) + '.signature',
    );
  }

  it('lets a 401 through untouched when the request carried no session', async () => {
    let failed: unknown = null;
    http.get(VENUES).subscribe({ error: (error: unknown) => (failed = error) });

    const sent = backend.expectOne(VENUES);
    expect(sent.request.headers.has('Authorization')).toBe(false);
    sent.flush(null, { status: 401, statusText: 'Unauthorized' });

    // No refresh attempted - if one were, backend.verify() in afterEach would fail on the
    // outstanding request rather than this assertion.
    expect(failed).not.toBeNull();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('does not sign anybody out over an anonymous 401', () => {
    // The visitor had no session to lose, but signOut() also clears the *stored* language and
    // anything else keyed off it, and a redirect throws away where they were going.
    http.get(VENUES).subscribe({ error: () => undefined });
    backend.expectOne(VENUES).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(TestBed.inject(AuthService).isSignedIn()).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('CONTROL: still redirects when a real session got a 401 and the refresh failed', () => {
    // Without this the test above proves only that the interceptor stopped doing anything at
    // all. An expired session is exactly what it exists for and must keep working.
    signIn();

    http.get(VENUES).subscribe({ error: () => undefined });

    const sent = backend.expectOne(VENUES);
    expect(sent.request.headers.has('Authorization')).toBe(true);
    sent.flush(null, { status: 401, statusText: 'Unauthorized' });

    // No refresh token stored, so AuthService answers false without a request, and the
    // interceptor takes the sign-out branch.
    expect(navigate).toHaveBeenCalledWith(['/sign-in']);
    expect(TestBed.inject(AuthService).isSignedIn()).toBe(false);
  });

  it('leaves a non-401 failure alone whether or not there is a session', () => {
    signIn();

    let failed: unknown = null;
    http.get(VENUES).subscribe({ error: (error: unknown) => (failed = error) });
    backend.expectOne(VENUES).flush(null, { status: 500, statusText: 'Server Error' });

    expect(failed).not.toBeNull();
    expect(navigate).not.toHaveBeenCalled();
  });
});
