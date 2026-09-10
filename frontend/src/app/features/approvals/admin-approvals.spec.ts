import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { EventDetail } from '../events/events.models';
import { AdminApprovals } from './admin-approvals';

/**
 * Approve and send-back have to leave the screen through the routes the contract names, and
 * send-back has to refuse to fire without a reason - a click that would earn a 400 is the
 * thing this exists to prevent.
 */
describe('AdminApprovals', () => {
  const base = `${environment.apiBaseUrl}/api/events`;

  let fixture: ComponentFixture<AdminApprovals>;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminApprovals],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(AdminApprovals);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function load(item: EventDetail | null = pending()): void {
    fixture.detectChanges();

    http.expectOne((r) => r.url === `${base}/pending-approval`).flush({
      items: item ? [item] : [],
      page: 1,
      pageSize: 12,
      totalCount: item ? 1 : 0,
      totalPages: item ? 1 : 0,
      hasPrevious: false,
      hasNext: false,
    });

    fixture.detectChanges();
  }

  it('says so when the queue is empty', () => {
    load(null);

    const note = fixture.nativeElement.querySelector('.note') as HTMLElement;
    expect(note.textContent).toContain('Nothing is waiting');
  });

  it('shows who submitted and what they wrote', () => {
    load();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Olivia Organizer');
    expect(text).toContain('Hands-on sessions');
    expect(text).toContain('Waiting Summit');
  });

  it('approves through the approve route and reloads afterwards', () => {
    load();

    const approve = fixture.nativeElement.querySelector(
      '.queue__decide .button--primary',
    ) as HTMLButtonElement;
    expect(approve.textContent?.trim()).toBe('Approve');
    approve.click();

    const request = http.expectOne(`${base}/event-1/approve`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({});
    request.flush({});

    http.expectOne((r) => r.url === `${base}/pending-approval`).flush(emptyPage());
    fixture.detectChanges();
  });

  it('does not send a rejection until there is a reason', () => {
    load();

    const reject = fixture.nativeElement.querySelector(
      '.queue__decide .button:not(.button--primary)',
    ) as HTMLButtonElement;
    expect(reject.disabled).toBe(true);
    reject.click();

    http.expectNone(`${base}/event-1/reject`);
  });

  it('sends the reason with a rejection and reloads afterwards', () => {
    load();

    const textarea = fixture.nativeElement.querySelector(
      '.queue__reason',
    ) as HTMLTextAreaElement;
    textarea.value = 'The room is too small for this.';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const reject = fixture.nativeElement.querySelector(
      '.queue__decide .button:not(.button--primary)',
    ) as HTMLButtonElement;
    expect(reject.disabled).toBe(false);
    reject.click();

    const request = http.expectOne(`${base}/event-1/reject`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ reason: 'The room is too small for this.' });
    request.flush({});

    http.expectOne((r) => r.url === `${base}/pending-approval`).flush(emptyPage());
    fixture.detectChanges();
  });

  it('shows the message the API wrote rather than one of its own', () => {
    load();

    (fixture.nativeElement.querySelector(
      '.queue__decide .button--primary',
    ) as HTMLButtonElement).click();

    http.expectOne(`${base}/event-1/approve`).flush(
      { detail: 'A Draft event cannot be approved.' },
      { status: 409, statusText: 'Conflict' },
    );

    fixture.detectChanges();

    const note = fixture.nativeElement.querySelector('.note--error') as HTMLElement;
    expect(note.textContent).toContain('cannot be approved');
  });

  function pending(): EventDetail {
    return {
      id: 'event-1',
      title: 'Waiting Summit',
      description: 'Hands-on sessions, bring a laptop.',
      organizerId: 'organizer-1',
      organizerName: 'Olivia Organizer',
      categoryId: 'category-1',
      categoryName: 'Software',
      categorySlug: null,
      venueId: 'venue-1',
      venueName: 'Main Auditorium',
      venueAddress: 'Teknopark Istanbul',
      venueCapacity: 250,
      startDate: '2026-10-15T10:00:00Z',
      endDate: '2026-10-15T14:00:00Z',
      registrationStartDate: '2026-09-15T00:00:00Z',
      registrationEndDate: '2026-10-15T10:00:00Z',
      capacity: 100,
      price: 0,
      status: 'PendingApproval',
      rejectionReason: null,
      coverImageUrl: 'https://cdn.example.com/events/cover.jpg',
      posterImageUrl: 'https://cdn.example.com/events/poster.jpg',
      requiredAttendeeFields: ['FirstName', 'Surname'],
      createdDate: '2026-09-01T00:00:00Z',
    };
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
});
