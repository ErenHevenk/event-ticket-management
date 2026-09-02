import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';
import { UserRole } from './core/auth/user-role';

/**
 * These routes are lazy and guarded, and every one of them binds its inputs from the route.
 * That combination has one silent failure: withComponentInputBinding sets every input the
 * route has no value for to undefined, which overwrites the component's own defaults. A
 * route that does this still compiles, still resolves and still mounts its component - it
 * just renders nothing useful. Nothing but mounting the route and looking at the result
 * catches it, which is what these tests do.
 */

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';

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
    localStorage.clear();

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

      expect(harness.routeNativeElement!.querySelector('.note')).toBeNull();
    });

    it('sends a signed-out visitor to the sign-in screen', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl(`/events/${EVENT_ID}/feedback`);

      expect(TestBed.inject(AuthService).isSignedIn()).toBe(false);
      expect(harness.routeNativeElement!.querySelector('form')).toBeNull();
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
    it('sends a signed-out visitor at the root to sign-in', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/');

      expect(TestBed.inject(Router).url).toBe('/sign-in');
    });

    it('sends a signed-in visitor at the root somewhere they can actually use', async () => {
      // The root used to redirect to sign-in unconditionally, and the sign-in screen
      // navigates here when it succeeds - so signing in put you straight back where you
      // started, with no error and nothing to explain it.
      const harness = await navigateAs('Participant', '/');

      expect(TestBed.inject(Router).url).not.toBe('/sign-in');
    });

    it('says so for a URL that matches nothing', async () => {
      const harness = await navigateAs('Participant', '/no-such-screen');

      // Without a catch-all this rendered an empty outlet: nothing on screen, nothing in
      // the console, indistinguishable from a screen that failed to load.
      expect(harness.routeNativeElement!.textContent).toContain('Page not found');
    });
  });

  describe('the description assistant route', () => {
    it('renders the form the assistant sits in', async () => {
      const harness = await navigateAs('Organizer', '/organizer/description-assistant');
      const element = harness.routeNativeElement!;

      expect(element.querySelector('app-ai-description-assistant')).not.toBeNull();
      expect(element.querySelector('input#draft-title')).not.toBeNull();
      expect(element.querySelector('textarea#draft-description')).not.toBeNull();
    });
  });
});
