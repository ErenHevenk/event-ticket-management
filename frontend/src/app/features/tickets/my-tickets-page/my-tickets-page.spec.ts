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

const TICKET: TicketListItem = {
  id: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b',
  eventId: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c',
  eventTitle: 'Angular and .NET Meetup',
  eventStartDate: '2026-10-01T09:00:00+00:00',
  ticketNumber: 'EVT-2026-482913',
  status: 'Active',
  createdDate: '2026-09-01T07:30:00+00:00',
};

describe('MyTicketsPage', () => {
  let fixture: ComponentFixture<MyTicketsPage>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  const rows = (): NodeListOf<HTMLAnchorElement> =>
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

  it('shows the loaded tickets, newest first as the API returned them', async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    await fixture.whenStable();

    expect(rows()).toHaveLength(1);
    expect(text()).toContain('Angular and .NET Meetup');
    expect(text()).toContain('EVT-2026-482913');
    expect(text()).toContain('Active');
  });

  it("links each row to that ticket's detail page", async () => {
    create();

    http.expectOne(MINE_URL).flush([TICKET]);
    await fixture.whenStable();

    expect(rows()[0].getAttribute('href')).toBe(`/tickets/${TICKET.id}`);
  });

  it('shows an empty-state note when the caller holds no tickets', async () => {
    create();

    http.expectOne(MINE_URL).flush([]);
    await fixture.whenStable();

    expect(rows()).toHaveLength(0);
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
