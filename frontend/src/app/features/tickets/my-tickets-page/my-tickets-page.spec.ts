import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { MyTicketsPage } from './my-tickets-page';
import { TicketListItem } from '../ticket.models';

const MINE_URL = `${environment.apiBaseUrl}/api/tickets/mine`;

const EVENT_A_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';
const EVENT_B_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5e';

const TICKET: TicketListItem = {
  id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b',
  eventId: EVENT_A_ID,
  eventTitle: 'Angular and .NET Meetup',
  eventStartDate: '2026-10-01T09:00:00+00:00',
  eventCoverImageUrl: 'https://cdn.example.com/events/meetup-cover.jpg',
  eventStatus: 'Published',
  ticketNumber: 'EVT-2026-482913',
  attendeeName: 'Pat Participant',
  status: 'Active',
  createdDate: '2026-09-01T07:30:00+00:00',
};

const FRIEND_TICKET: TicketListItem = {
  id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5f',
  eventId: EVENT_A_ID,
  eventTitle: 'Angular and .NET Meetup',
  eventStartDate: '2026-10-01T09:00:00+00:00',
  eventCoverImageUrl: 'https://cdn.example.com/events/meetup-cover.jpg',
  eventStatus: 'Published',
  ticketNumber: 'EVT-2026-482914',
  attendeeName: 'Alex Friend',
  status: 'Active',
  createdDate: '2026-09-01T07:30:01+00:00',
};

const OTHER_EVENT_TICKET: TicketListItem = {
  id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a60',
  eventId: EVENT_B_ID,
  eventTitle: 'Rooftop Jazz Night',
  eventStartDate: '2026-09-20T19:00:00+00:00',
  eventCoverImageUrl: 'https://cdn.example.com/events/jazz-cover.jpg',
  eventStatus: 'Completed',
  ticketNumber: 'EVT-2026-000001',
  attendeeName: 'Pat Participant',
  status: 'CheckedIn',
  createdDate: '2026-08-01T07:30:00+00:00',
};

describe('MyTicketsPage', () => {
  let fixture: ComponentFixture<MyTicketsPage>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  // A lone-ticket event's head is an <a>; anything else's is a <button> - both share the class.
  const eventHeads = (): HTMLElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.ticket-card__head'));
  const ticketRows = (): NodeListOf<HTMLAnchorElement> =>
    fixture.nativeElement.querySelectorAll('.ticket-stub__link');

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
  });

  function create(): void {
    fixture = TestBed.createComponent(MyTicketsPage);
  }

  it('groups several tickets to the same event under one row', async () => {
    create();

    http.expectOne(MINE_URL).flush([FRIEND_TICKET, TICKET]);
    await fixture.whenStable();

    expect(eventHeads()).toHaveLength(1);
    expect(text()).toContain('Angular and .NET Meetup');
    expect(text()).toContain('2 tickets');
  });

  it("shows the event's own cover photograph on its card", async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    await fixture.whenStable();

    const image = fixture.nativeElement.querySelector('.ticket-card__cover') as HTMLImageElement;
    expect(image.src).toBe(TICKET.eventCoverImageUrl);
  });

  it('drops the cover photograph area when it fails to load, rather than an empty box', async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    await fixture.whenStable();

    const image = fixture.nativeElement.querySelector('.ticket-card__cover') as HTMLImageElement;
    image.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.ticket-card__cover')).toBeNull();
    // The card still opens and reads fine without a photograph.
    expect(text()).toContain('Angular and .NET Meetup');
  });

  it('a single event opens by itself, showing both attendees', async () => {
    create();

    http.expectOne(MINE_URL).flush([FRIEND_TICKET, TICKET]);
    await fixture.whenStable();

    expect(ticketRows()).toHaveLength(2);
    expect(text()).toContain('Alex Friend');
    expect(text()).toContain('Pat Participant');
  });

  it('several events each get their own row, collapsed until opened', async () => {
    create();

    // Event A (TICKET + FRIEND_TICKET) has two tickets, so it stays an expand/collapse card
    // even though there are several events - only a *lone* ticket becomes a direct link.
    http.expectOne(MINE_URL).flush([TICKET, FRIEND_TICKET, OTHER_EVENT_TICKET]);
    await fixture.whenStable();

    expect(eventHeads()).toHaveLength(2);
    expect(ticketRows()).toHaveLength(0);

    eventHeads()[0].click();
    await fixture.whenStable();

    expect(ticketRows()).toHaveLength(2);
  });

  it('closing an open event hides its tickets again', async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET, FRIEND_TICKET]);
    await fixture.whenStable();

    // The only event held, so it opens by itself.
    expect(ticketRows()).toHaveLength(2);

    eventHeads()[0].click();
    await fixture.whenStable();

    expect(ticketRows()).toHaveLength(0);
  });

  it('a lone ticket for an event is a direct link to that ticket, not an expand step', async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    await fixture.whenStable();

    const head = eventHeads()[0];
    expect(head.tagName).toBe('A');
    expect(head.getAttribute('href')).toBe(`/tickets/${TICKET.id}`);
    expect(head.hasAttribute('aria-expanded')).toBe(false);
    expect(ticketRows()).toHaveLength(0);
  });

  it("links each ticket row to that ticket's detail page, for an event holding more than one", async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET, FRIEND_TICKET]);
    await fixture.whenStable();

    expect(ticketRows()[0].getAttribute('href')).toBe(`/tickets/${TICKET.id}`);
    expect(ticketRows()[1].getAttribute('href')).toBe(`/tickets/${FRIEND_TICKET.id}`);
  });

  it('offers a review link on a card for a completed event', async () => {
    create();

    http.expectOne(MINE_URL).flush([OTHER_EVENT_TICKET]);
    await fixture.whenStable();

    const link = fixture.nativeElement.querySelector(
      '.ticket-card__review',
    ) as HTMLAnchorElement;
    expect(link).not.toBeNull();
    expect(link.getAttribute('href')).toBe(`/events/${EVENT_B_ID}/feedback`);
  });

  it('offers no review link for an event that has not happened yet', async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.ticket-card__review')).toBeNull();
  });

  it('shows an empty-state note when the caller holds no tickets', async () => {
    create();

    http.expectOne(MINE_URL).flush([]);
    await fixture.whenStable();

    expect(eventHeads()).toHaveLength(0);
    expect(text()).toContain('You have not registered for any events yet.');
  });

  it('shows an error note when the request fails, not an empty list', async () => {
    create();

    http.expectOne(MINE_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('could not be loaded');
    expect(text()).not.toContain('have not registered');
  });
});
