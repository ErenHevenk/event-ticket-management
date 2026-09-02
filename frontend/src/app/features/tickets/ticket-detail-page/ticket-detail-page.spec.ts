import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TicketDetailPage } from './ticket-detail-page';
import { TicketDetails } from '../ticket.models';

const TICKET_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const OTHER_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5d';
const TICKET_URL = `${environment.apiBaseUrl}/api/tickets/${TICKET_ID}`;
const CANCEL_URL = `${TICKET_URL}/cancel`;

const ACTIVE_TICKET: TicketDetails = {
  id: TICKET_ID,
  eventId: '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c',
  eventTitle: 'Angular and .NET Meetup',
  eventStartDate: '2026-10-01T09:00:00+00:00',
  ticketNumber: 'EVT-2026-482913',
  attendeeName: 'Pat Participant',
  qrCodeImage: 'data:image/png;base64,fake-image-bytes',
  status: 'Active',
  createdDate: '2026-09-01T07:30:00+00:00',
};

describe('TicketDetailPage', () => {
  let fixture: ComponentFixture<TicketDetailPage>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  const qrImage = (): HTMLImageElement | null =>
    fixture.nativeElement.querySelector('.ticket-detail__qr');
  const cancelButton = (): HTMLButtonElement | null =>
    fixture.nativeElement.querySelector('.ticket-detail__cancel');
  const confirmButton = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('.ticket-detail__confirm-actions button:nth-child(1)');
  const abortButton = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('.ticket-detail__confirm-actions button:nth-child(2)');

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

  async function createFor(id: string): Promise<void> {
    fixture = TestBed.createComponent(TicketDetailPage);
    fixture.componentRef.setInput('id', id);
    await fixture.whenStable();
  }

  it('loads the ticket and shows its QR image while active', async () => {
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
    await fixture.whenStable();

    expect(text()).toContain('Angular and .NET Meetup');
    expect(text()).toContain('EVT-2026-482913');
    expect(text()).toContain('Pat Participant');
    expect(qrImage()?.getAttribute('src')).toBe(ACTIVE_TICKET.qrCodeImage);
  });

  it('hides the QR image and the cancel button once the ticket is no longer active', async () => {
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush({ ...ACTIVE_TICKET, status: 'CheckedIn' });
    await fixture.whenStable();

    expect(qrImage()).toBeNull();
    expect(cancelButton()).toBeNull();
    expect(text()).toContain('shown only while the ticket is active');
  });

  it('shows an error note when the ticket fails to load', async () => {
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(text()).toContain('This ticket could not be loaded.');
  });

  it('keeps the ticket active when the cancel confirmation is aborted', async () => {
    await createFor(TICKET_ID);
    http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
    await fixture.whenStable();

    cancelButton()!.click();
    await fixture.whenStable();
    abortButton().click();
    await fixture.whenStable();

    expect(cancelButton()).not.toBeNull();
    http.expectNone(CANCEL_URL);
  });

  it('cancels the ticket and shows the updated status', async () => {
    await createFor(TICKET_ID);
    http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
    await fixture.whenStable();

    cancelButton()!.click();
    await fixture.whenStable();
    confirmButton().click();
    await fixture.whenStable();

    const request = http.expectOne(CANCEL_URL);
    expect(request.request.method).toBe('POST');
    request.flush(null);
    await fixture.whenStable();

    expect(qrImage()).toBeNull();
    expect(text()).toContain('Cancelled');
  });

  it('shows an error and leaves the ticket active when cancel fails', async () => {
    await createFor(TICKET_ID);
    http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
    await fixture.whenStable();

    cancelButton()!.click();
    await fixture.whenStable();
    confirmButton().click();
    await fixture.whenStable();

    http.expectOne(CANCEL_URL).flush(null, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(text()).toContain('could not be cancelled');
    expect(qrImage()).not.toBeNull();
  });

  it('does not let a stale response overwrite the ticket after the id changes', async () => {
    await createFor(TICKET_ID);
    const staleRequest = http.expectOne(TICKET_URL);

    fixture.componentRef.setInput('id', OTHER_ID);
    await fixture.whenStable();

    const freshUrl = `${environment.apiBaseUrl}/api/tickets/${OTHER_ID}`;
    http
      .expectOne(freshUrl)
      .flush({ ...ACTIVE_TICKET, id: OTHER_ID, ticketNumber: 'EVT-2026-000002' });
    await fixture.whenStable();

    // The abandoned first request resolves after the second one already landed.
    staleRequest.flush(ACTIVE_TICKET);
    await fixture.whenStable();

    expect(text()).toContain('EVT-2026-000002');
    expect(text()).not.toContain(ACTIVE_TICKET.ticketNumber);
  });
});
