import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { EventFeedbackSection } from './event-feedback-section';

const EVENT_A = '0199a1b2-c3d4-7e5f-8a9b-00000000000a';
const EVENT_B = '0199a1b2-c3d4-7e5f-8a9b-00000000000b';

/**
 * The real AuthService, holding a token that says what this test needs it to say. Replacing
 * the service with a stub would take the role computation out of the test as well, and the
 * role is half of what these assertions are about.
 */
function signInAs(role: 'Participant' | 'Organizer' | 'Admin' | 'Staff'): void {
  TestBed.inject(AuthService).setAccessToken(
    'header.' +
      btoa(
        JSON.stringify({
          sub: '0199a1b2-c3d4-7e5f-8a9b-000000000001',
          name: 'Pat Participant',
          email: 'pat@eventticket.local',
          role,
          exp: Math.floor(Date.now() / 1000) + 3600,
        }),
      ) +
      '.signature',
  );
}

function reviewsOf(
  eventId: string,
  options: {
    totalCount?: number;
    averageRating?: number;
    distribution?: Record<string, number>;
    comments?: { author: string; comment: string; rating?: number; date?: string }[];
    page?: number;
    totalPages?: number;
    commentCount?: number;
  } = {},
) {
  const comments = options.comments ?? [];
  const page = options.page ?? 1;
  const totalPages = options.totalPages ?? 1;

  return {
    eventId,
    totalCount: options.totalCount ?? comments.length,
    averageRating: options.averageRating ?? 5,
    ratingDistribution: options.distribution ?? { '1': 0, '2': 0, '3': 0, '4': 0, '5': comments.length },
    comments: {
      items: comments.map((entry, index) => ({
        id: `${eventId}-${page}-${index}`,
        authorName: entry.author,
        rating: entry.rating ?? 5,
        comment: entry.comment,
        createdDate: entry.date ?? '2026-08-24T08:00:00+00:00',
      })),
      page,
      pageSize: 5,
      totalCount: options.commentCount ?? comments.length,
      totalPages,
      hasPrevious: page > 1,
      hasNext: page < totalPages,
    },
  };
}

describe('EventFeedbackSection', () => {
  let fixture: ComponentFixture<EventFeedbackSection>;
  let http: HttpTestingController;

  const element = () => fixture.nativeElement as HTMLElement;
  const text = () => element().textContent ?? '';

  const publicRequests = (id: string): TestRequest[] =>
    http.match(
      (request) => request.url === `${environment.apiBaseUrl}/api/events/${id}/feedback/public`,
    );

  const ticketRequests = (): TestRequest[] =>
    http.match((request) => request.url === `${environment.apiBaseUrl}/api/tickets/mine`);

  async function settle(): Promise<void> {
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
  }

  async function mount(eventId: string, status: string | null = 'Completed'): Promise<void> {
    fixture = TestBed.createComponent(EventFeedbackSection);
    fixture.componentRef.setInput('eventId', eventId);
    fixture.componentRef.setInput('eventStatus', status);
    await settle();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpTestingController);

    // The choice is persisted, so a spec that changes it would otherwise leak into the next.
    TestBed.inject(TranslationService).setLanguage('en');
  });

  it('shows the average, the distribution and the comments to a signed-out visitor', async () => {
    await mount(EVENT_A);

    // No token is involved: the section must not ask for the caller's tickets when nobody
    // is signed in - that request would 401 on a page that is otherwise entirely public.
    expect(ticketRequests()).toHaveLength(0);

    publicRequests(EVENT_A)[0].flush(
      reviewsOf(EVENT_A, {
        totalCount: 2,
        averageRating: 4.5,
        distribution: { '1': 0, '2': 0, '3': 0, '4': 1, '5': 1 },
        comments: [
          { author: 'Pat Participant', comment: 'Worth the afternoon.', rating: 5 },
          { author: 'Robin Participant', comment: 'Good, a bit long.', rating: 4 },
        ],
      }),
    );
    await settle();

    expect(text()).toContain('4.5');
    expect(text()).toContain('2 ratings');
    expect(text()).toContain('Worth the afternoon.');
    expect(text()).toContain('Pat Participant');
    expect(text()).toContain('Robin Participant');

    const widths = [...element().querySelectorAll<HTMLElement>('.distribution__bar')].map(
      (bar) => bar.style.width,
    );
    // Five stars first, and each bar is a share of every rating rather than of the biggest.
    expect(widths).toEqual(['50%', '50%', '0%', '0%', '0%']);
  });

  it('asks for the first page of the new event when the id changes', async () => {
    await mount(EVENT_A);
    publicRequests(EVENT_A)[0].flush(
      reviewsOf(EVENT_A, { comments: [{ author: 'Pat', comment: 'On event A.' }] }),
    );
    await settle();

    fixture.componentRef.setInput('eventId', EVENT_B);
    await settle();

    const [request] = publicRequests(EVENT_B);
    expect(request.request.params.get('page')).toBe('1');

    request.flush(reviewsOf(EVENT_B, { comments: [{ author: 'Robin', comment: 'On event B.' }] }));
    await settle();

    expect(text()).toContain('On event B.');
    expect(text()).not.toContain('On event A.');
  });

  it('says so deliberately when there is nothing at all', async () => {
    await mount(EVENT_A);

    publicRequests(EVENT_A)[0].flush(
      reviewsOf(EVENT_A, { totalCount: 0, averageRating: 0, comments: [] }),
    );
    await settle();

    expect(text()).toContain('No reviews yet');
    // No average, no distribution, no empty list - one sentence and nothing else.
    expect(element().querySelector('.overview')).toBeNull();
    expect(element().querySelector('.comments')).toBeNull();
  });

  it('separates "rated but nobody wrote anything" from "nothing at all"', async () => {
    await mount(EVENT_A);

    publicRequests(EVENT_A)[0].flush(
      reviewsOf(EVENT_A, {
        totalCount: 3,
        averageRating: 4,
        distribution: { '1': 0, '2': 0, '3': 1, '4': 1, '5': 1 },
        comments: [],
        commentCount: 0,
      }),
    );
    await settle();

    // The average is there, so the empty comment list is not a list that failed to load.
    expect(text()).toContain('3 ratings');
    expect(text()).toContain('nobody has written a comment yet');
    expect(text()).not.toContain('No reviews yet');
  });

  it('renders a comment as text, never as markup', async () => {
    await mount(EVENT_A);

    publicRequests(EVENT_A)[0].flush(
      reviewsOf(EVENT_A, {
        comments: [{ author: 'Pat', comment: '<img src=x onerror="alert(1)"> and <b>bold</b>' }],
      }),
    );
    await settle();

    const body = element().querySelector('.comment__body');
    expect(body?.textContent).toContain('<img src=x onerror="alert(1)">');
    // The control: the same text is on screen, but no element came out of it.
    expect(element().querySelector('.comment__body img')).toBeNull();
    expect(element().querySelector('.comment__body b')).toBeNull();
  });

  it('pages through the comments and keeps the numbers still', async () => {
    await mount(EVENT_A);

    publicRequests(EVENT_A)[0].flush(
      reviewsOf(EVENT_A, {
        totalCount: 6,
        averageRating: 4.2,
        comments: [{ author: 'Pat', comment: 'Page one.' }],
        commentCount: 6,
        totalPages: 2,
      }),
    );
    await settle();

    const next = [...element().querySelectorAll<HTMLButtonElement>('.pager button')].find(
      (button) => button.textContent?.includes('Next'),
    );
    expect(next?.disabled).toBe(false);
    next!.click();
    await settle();

    const [request] = publicRequests(EVENT_A);
    expect(request.request.params.get('page')).toBe('2');

    request.flush(
      reviewsOf(EVENT_A, {
        totalCount: 6,
        averageRating: 4.2,
        comments: [{ author: 'Robin', comment: 'Page two.' }],
        commentCount: 6,
        page: 2,
        totalPages: 2,
      }),
    );
    await settle();

    expect(text()).toContain('Page two.');
    expect(text()).not.toContain('Page one.');
    // The numbers are over every rating, so they do not move with the page.
    expect(text()).toContain('6 ratings');
  });

  it('offers the way in to a participant who was there', async () => {
    signInAs('Participant');
    await mount(EVENT_A);

    publicRequests(EVENT_A)[0].flush(reviewsOf(EVENT_A, { totalCount: 0, comments: [] }));
    ticketRequests()[0].flush([{ id: 'ticket-1', eventId: EVENT_A }]);
    await settle();

    const link = element().querySelector<HTMLAnchorElement>('.reviews__invite a');
    expect(link).not.toBeNull();
    expect(link!.getAttribute('href')).toBe(`/events/${EVENT_A}/feedback`);
  });

  it('does not offer it to a participant who holds no ticket for this event', async () => {
    signInAs('Participant');
    await mount(EVENT_A);

    publicRequests(EVENT_A)[0].flush(reviewsOf(EVENT_A, { totalCount: 0, comments: [] }));
    // A ticket, but for something else entirely - the control for the test above.
    ticketRequests()[0].flush([{ id: 'ticket-1', eventId: EVENT_B }]);
    await settle();

    expect(element().querySelector('.reviews__invite')).toBeNull();
  });

  it('does not offer it before the event is over, and does not even ask about tickets', async () => {
    signInAs('Participant');
    await mount(EVENT_A, 'Published');

    publicRequests(EVENT_A)[0].flush(reviewsOf(EVENT_A, { totalCount: 0, comments: [] }));
    await settle();

    expect(ticketRequests()).toHaveLength(0);
    expect(element().querySelector('.reviews__invite')).toBeNull();
  });

  it('does not offer it to an organizer, whose panel is the other screen', async () => {
    signInAs('Organizer');
    await mount(EVENT_A);

    publicRequests(EVENT_A)[0].flush(reviewsOf(EVENT_A, { totalCount: 0, comments: [] }));
    await settle();

    expect(ticketRequests()).toHaveLength(0);
    expect(element().querySelector('.reviews__invite')).toBeNull();
  });

  it('says the event is gone on a 404, and something generic otherwise', async () => {
    await mount(EVENT_A);
    publicRequests(EVENT_A)[0].flush(null, { status: 404, statusText: 'Not Found' });
    await settle();

    expect(text()).toContain('This event does not exist.');

    await mount(EVENT_B);
    publicRequests(EVENT_B)[0].flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(text()).toContain('Reviews could not be loaded.');
  });

  it('re-reads its error in the language chosen afterwards', async () => {
    await mount(EVENT_A);
    publicRequests(EVENT_A)[0].flush(null, { status: 404, statusText: 'Not Found' });
    await settle();

    TestBed.inject(TranslationService).setLanguage('tr');
    await settle();

    expect(text()).toContain('Bu etkinlik mevcut değil.');
  });
});
