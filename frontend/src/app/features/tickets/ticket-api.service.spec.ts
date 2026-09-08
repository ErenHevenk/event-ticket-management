import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { TicketApiService } from './ticket-api.service';

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const TICKET_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';

describe('TicketApiService', () => {
  let service: TicketApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    service = TestBed.inject(TicketApiService);
    http = TestBed.inject(HttpTestingController);
  });

  it('posts to the event to register a single, unattributed seat by default', () => {
    service.register(EVENT_ID).subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/events/${EVENT_ID}/tickets`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ attendees: [] });
    request.flush([]);
  });

  it('posts one attendee per ticket claimed', () => {
    const attendees = [
      { firstName: 'Pat', surname: 'Participant', dateOfBirth: null, gender: null, nationality: null, idNumber: null },
      { firstName: 'Alex', surname: 'Friend', dateOfBirth: null, gender: null, nationality: null, idNumber: null },
    ];

    service.register(EVENT_ID, attendees).subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/events/${EVENT_ID}/tickets`);
    expect(request.request.body).toEqual({ attendees });
    request.flush([]);
  });

  it("gets the caller's own tickets", () => {
    service.mine().subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/tickets/mine`);
    expect(request.request.method).toBe('GET');
    request.flush([]);
  });

  it('gets one ticket by id', () => {
    service.byId(TICKET_ID).subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/tickets/${TICKET_ID}`);
    expect(request.request.method).toBe('GET');
    request.flush({});
  });

  it('posts to cancel a ticket', () => {
    service.cancel(TICKET_ID).subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/tickets/${TICKET_ID}/cancel`);
    expect(request.request.method).toBe('POST');
    request.flush(null);
  });
});
