import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TranslationService } from '../../../core/i18n/translation.service';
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
  eventCategory: 'Software',
  // Software is one of the founding rows: it has events, so ADR-0208's migration kept it and
  // it carries no slug. The scene tests below therefore exercise the name-matching path, which
  // is the one an Admin-typed category still takes.
  eventCategorySlug: null,
  eventImageUrl: null,
  venueName: 'Main Auditorium',
  venueAddress: 'Teknopark Istanbul, Pendik',
  venueCity: 'Istanbul',
  ticketNumber: 'EVT-2026-482913',
  attendeeName: 'Pat Participant',
  attendeeDateOfBirth: '1995-04-01',
  attendeeGender: 'PreferNotToSay',
  attendeeNationality: 'UnitedKingdom',
  attendeeIdNumberMasked: null,
  qrCodeImage: 'data:image/png;base64,fake-image-bytes',
  status: 'Active',
  createdDate: '2026-09-01T07:30:00+00:00',
  pricePaid: 0,
  purchaseId: null,
};

/**
 * `date: 'HH:mm'` renders in the reader's own zone, so the expected string is computed the
 * same way rather than written as a literal: a hard-coded '09:00' passes in UTC and fails on
 * the machine this was written on, which is three hours ahead of it.
 */
const localTime = (iso: string): string => {
  const at = new Date(iso);
  const hours = String(at.getHours()).padStart(2, '0');
  const minutes = String(at.getMinutes()).padStart(2, '0');

  return `${hours}:${minutes}`;
};

describe('TicketDetailPage', () => {
  let fixture: ComponentFixture<TicketDetailPage>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  const qrImage = (): HTMLImageElement | null =>
    fixture.nativeElement.querySelector('.stub__qr');
  const cancelButton = (): HTMLButtonElement | null =>
    fixture.nativeElement.querySelector('.ticket-detail__cancel');
  const confirmButton = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('.ticket-detail__confirm-actions button:nth-child(1)');
  const abortButton = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('.ticket-detail__confirm-actions button:nth-child(2)');
  const intro = (): HTMLElement | null => fixture.nativeElement.querySelector('.ticket-intro');
  const photo = (): HTMLElement | null => fixture.nativeElement.querySelector('.stub__photo');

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

    // TranslationService persists the chosen language to localStorage, which survives past
    // this test's own TestBed - reset explicitly so the one test below that switches to 'tr'
    // cannot leave every test after it (in this file or the next) reading Turkish.
    TestBed.inject(TranslationService).setLanguage('en');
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

  it('says nothing about price on a free ticket', async () => {
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
    await fixture.whenStable();

    expect(text()).not.toContain('Price paid');
  });

  it('shows what was paid, formatted, on a ticket that cost something', async () => {
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush({ ...ACTIVE_TICKET, pricePaid: 1250.5 });
    await fixture.whenStable();

    expect(text()).toContain('Price paid');
    expect(text()).toContain('1,250.50');
  });

  it('formats the price in the reader\'s own language, not always English', async () => {
    // Pins the bug the merge onto #135's i18n introduced: money(amount) hardcoded 'en' while
    // the label around it started reading i18n.t(...), so a Turkish reader saw an English
    // thousands separator next to a translated word. Setting the language before the ticket
    // loads is what would have failed before formatTry(amount, this.i18n.language()).
    await TestBed.inject(TranslationService).setLanguage('tr');
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush({ ...ACTIVE_TICKET, pricePaid: 1250.5 });
    await fixture.whenStable();

    expect(text()).toContain('1.250,50');
    expect(text()).not.toContain('1,250.50');
  });

  it('says where to go, not only what and when', async () => {
    // A ticket whose venue is only on another screen is a ticket somebody has to hold in one
    // hand while navigating with the other.
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
    await fixture.whenStable();

    expect(text()).toContain('Main Auditorium');
    expect(text()).toContain('Teknopark Istanbul, Pendik');
    expect(text()).toContain('Istanbul');
  });

  it('does not repeat the city when the address already ends with it', async () => {
    // The seeded venues' own address already ends in the city - found on a real ticket, not
    // in this fixture, which is exactly why it needed its own test rather than trusting the
    // fixture above to have caught it.
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush({
      ...ACTIVE_TICKET,
      venueAddress: 'Teknopark Istanbul, Pendik, Istanbul',
    });
    await fixture.whenStable();

    expect(text()).toContain('Teknopark Istanbul, Pendik, Istanbul');
    expect(text()).not.toContain('Istanbul, Istanbul');
  });

  it('shows when the event starts, once', async () => {
    await createFor(TICKET_ID);

    http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
    await fixture.whenStable();

    // The time is rendered in the reader's own zone, so the expected string is computed the
    // same way rather than written as a literal - a hard-coded '09:00' passes in UTC and
    // fails in Istanbul, which is where this is being written.
    expect(text()).toContain(localTime(ACTIVE_TICKET.eventStartDate));
    expect(text().match(/1 Oct 2026/g) ?? []).toHaveLength(1);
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

  describe('the reveal burst', () => {
    it('plays over the ticket rather than in front of it - both are visible together', async () => {
      await createFor(TICKET_ID);
      http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
      await fixture.whenStable();

      expect(intro()).not.toBeNull();
      expect(intro()?.className).toContain('ticket-intro--software');
      expect(text()).toContain('Angular and .NET Meetup');
      expect(qrImage()).not.toBeNull();
    });

    it('picks a different scene for a different category', async () => {
      await createFor(TICKET_ID);
      http.expectOne(TICKET_URL).flush({ ...ACTIVE_TICKET, eventCategory: 'Music' });
      await fixture.whenStable();

      expect(intro()?.className).toContain('ticket-intro--music');
    });

    it('takes the scene from the slug, not the translated name', async () => {
      // ADR-0208 end to end: a Turkish participant's ticket says Konser, and the scene behind
      // it is still the concert one. Matching on the name would have missed it.
      await createFor(TICKET_ID);
      http
        .expectOne(TICKET_URL)
        .flush({ ...ACTIVE_TICKET, eventCategory: 'Konser', eventCategorySlug: 'concert' });
      await fixture.whenStable();

      expect(intro()?.className).toContain('ticket-intro--music');
    });

    it('falls back to a generic scene for a category nothing else matches', async () => {
      await createFor(TICKET_ID);
      http.expectOne(TICKET_URL).flush({ ...ACTIVE_TICKET, eventCategory: 'Cooking' });
      await fixture.whenStable();

      expect(intro()?.className).toContain('ticket-intro--celebration');
    });

    it('plays again for the next ticket rather than carrying the first one\'s over', async () => {
      // A changed class alone would not prove much - Angular can update a binding on a
      // component instance it never tore down, and a CSS animation does not restart just
      // because a class name changed under it. The element itself has to be a fresh node for
      // the burst to actually replay, so that is what this asserts.
      await createFor(TICKET_ID);
      http.expectOne(TICKET_URL).flush(ACTIVE_TICKET);
      await fixture.whenStable();
      const firstIntroElement = intro();

      fixture.componentRef.setInput('id', OTHER_ID);
      await fixture.whenStable();
      http
        .expectOne(`${environment.apiBaseUrl}/api/tickets/${OTHER_ID}`)
        .flush({ ...ACTIVE_TICKET, id: OTHER_ID, eventCategory: 'Sports' });
      await fixture.whenStable();

      expect(intro()).not.toBe(firstIntroElement);
      expect(intro()?.className).toContain('ticket-intro--sports');
      expect(intro()?.className).not.toContain('ticket-intro--software');
    });
  });

  describe('the stub photo', () => {
    it("uses the event's own uploaded photo when there is one", async () => {
      await createFor(TICKET_ID);
      http
        .expectOne(TICKET_URL)
        .flush({ ...ACTIVE_TICKET, eventImageUrl: 'https://cdn.example.com/events/athena.jpg' });
      await fixture.whenStable();

      expect(photo()?.style.backgroundImage).toContain('https://cdn.example.com/events/athena.jpg');
      expect(photo()?.className).toContain('stub__photo--photo');
    });

    it("falls back to the category's own still when the event has no photo of its own", async () => {
      await createFor(TICKET_ID);
      http.expectOne(TICKET_URL).flush({ ...ACTIVE_TICKET, eventImageUrl: null });
      await fixture.whenStable();

      // ACTIVE_TICKET is Software with no slug, matched by name the same way the reveal
      // scene's own legacy path is.
      expect(photo()?.style.backgroundImage).toContain('ticket-poster-software.jpg');
      expect(photo()?.className).toContain('stub__photo--photo');
    });

    it('stays plain when neither the event nor the category has an image', async () => {
      await createFor(TICKET_ID);
      http
        .expectOne(TICKET_URL)
        .flush({ ...ACTIVE_TICKET, eventImageUrl: null, eventCategory: 'Cooking' });
      await fixture.whenStable();

      expect(photo()?.style.backgroundImage).toBeFalsy();
      expect(photo()?.className).not.toContain('stub__photo--photo');
    });
  });
});
