import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { MyTicketsPage } from './my-tickets-page';
import { TicketListItem } from '../ticket.models';
import { WaitlistEntry } from '../waitlist.models';

const MINE_URL = `${environment.apiBaseUrl}/api/tickets/mine`;
const WAITLIST_MINE_URL = `${environment.apiBaseUrl}/api/waitlist/mine`;

const EVENT_A_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';
const EVENT_B_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5e';

const TICKET: TicketListItem = {
  id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b',
  eventId: EVENT_A_ID,
  eventTitle: 'Angular and .NET Meetup',
  eventStartDate: '2026-10-01T09:00:00+00:00',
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
  ticketNumber: 'EVT-2026-000001',
  attendeeName: 'Pat Participant',
  status: 'CheckedIn',
  createdDate: '2026-08-01T07:30:00+00:00',
};

const WAITLIST_ENTRY: WaitlistEntry = {
  eventId: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5d',
  eventTitle: 'Rooftop Jazz Night',
  eventStartDate: '2026-09-20T19:00:00+00:00',
  position: 2,
  createdDate: '2026-09-01T08:00:00+00:00',
};

describe('MyTicketsPage', () => {
  let fixture: ComponentFixture<MyTicketsPage>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  const eventHeads = (): HTMLButtonElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.event-group__head'));
  const ticketRows = (): NodeListOf<HTMLAnchorElement> =>
    fixture.nativeElement.querySelectorAll('.ticket-row__link');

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

  /** Every test triggers both requests on construction; flush the waitlist one when it isn't the focus. */
  function flushEmptyWaitlist(): void {
    http.expectOne(WAITLIST_MINE_URL).flush([]);
  }

  it('groups several tickets to the same event under one row', async () => {
    create();

    http.expectOne(MINE_URL).flush([FRIEND_TICKET, TICKET]);
    flushEmptyWaitlist();
    await fixture.whenStable();

    expect(eventHeads()).toHaveLength(1);
    expect(text()).toContain('Angular and .NET Meetup');
    expect(text()).toContain('2 tickets');
  });

  it('a single event opens by itself, showing both attendees', async () => {
    create();

    http.expectOne(MINE_URL).flush([FRIEND_TICKET, TICKET]);
    flushEmptyWaitlist();
    await fixture.whenStable();

    expect(ticketRows()).toHaveLength(2);
    expect(text()).toContain('Alex Friend');
    expect(text()).toContain('Pat Participant');
  });

  it('several events each get their own row, collapsed until opened', async () => {
    create();

    http.expectOne(MINE_URL).flush([OTHER_EVENT_TICKET, TICKET]);
    flushEmptyWaitlist();
    await fixture.whenStable();

    expect(eventHeads()).toHaveLength(2);
    expect(ticketRows()).toHaveLength(0);

    eventHeads()[0].click();
    await fixture.whenStable();

    expect(ticketRows()).toHaveLength(1);
  });

  it('closing an open event hides its tickets again', async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    flushEmptyWaitlist();
    await fixture.whenStable();

    expect(ticketRows()).toHaveLength(1);

    eventHeads()[0].click();
    await fixture.whenStable();

    expect(ticketRows()).toHaveLength(0);
  });

  it("links each ticket row to that ticket's detail page", async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    flushEmptyWaitlist();
    await fixture.whenStable();

    expect(ticketRows()[0].getAttribute('href')).toBe(`/tickets/${TICKET.id}`);
  });

  it('shows an empty-state note when the caller holds no tickets', async () => {
    create();

    http.expectOne(MINE_URL).flush([]);
    flushEmptyWaitlist();
    await fixture.whenStable();

    expect(eventHeads()).toHaveLength(0);
    expect(text()).toContain('You have not registered for any events yet.');
  });

  it('shows an error note when the request fails, not an empty list', async () => {
    create();

    http.expectOne(MINE_URL).flush(null, { status: 500, statusText: 'Server Error' });
    flushEmptyWaitlist();
    await fixture.whenStable();

    expect(text()).toContain('could not be loaded');
    expect(text()).not.toContain('have not registered');
  });

  // --- the waitlist list -----------------------------------------------------------------

  it('shows an empty-state note when the caller is waiting for nothing', async () => {
    create();

    http.expectOne(MINE_URL).flush([]);
    http.expectOne(WAITLIST_MINE_URL).flush([]);
    await fixture.whenStable();

    expect(text()).toContain('You are not waiting for any events.');
  });

  it('shows each waitlist entry with its position', async () => {
    create();

    http.expectOne(MINE_URL).flush([]);
    http.expectOne(WAITLIST_MINE_URL).flush([WAITLIST_ENTRY]);
    await fixture.whenStable();

    expect(text()).toContain('Rooftop Jazz Night');
    expect(text()).toContain('Position 2');
  });

  it('leaving a waitlist entry removes it and reloads the list', async () => {
    create();

    http.expectOne(MINE_URL).flush([]);
    http.expectOne(WAITLIST_MINE_URL).flush([WAITLIST_ENTRY]);
    await fixture.whenStable();

    const leaveButton: HTMLButtonElement = fixture.nativeElement.querySelector(
      '.ticket-row__leave',
    );
    leaveButton.click();
    await fixture.whenStable();

    http
      .expectOne({ url: `${environment.apiBaseUrl}/api/events/${WAITLIST_ENTRY.eventId}/waitlist`, method: 'DELETE' })
      .flush(null);
    await fixture.whenStable();

    http.expectOne(WAITLIST_MINE_URL).flush([]);
    await fixture.whenStable();

    expect(text()).toContain('You are not waiting for any events.');
  });

  it('shows an error note when the waitlist request fails', async () => {
    create();

    http.expectOne(MINE_URL).flush([]);
    http.expectOne(WAITLIST_MINE_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('waitlist could not be loaded');
  });
});
