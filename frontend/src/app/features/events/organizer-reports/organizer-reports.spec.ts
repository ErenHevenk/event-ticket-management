import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { EventReportRow, OrganizerReport, OrganizerReportTotals } from '../events.models';
import { OrganizerReports } from './organizer-reports';

/**
 * The screen's one real obligation is not to be clever: the totals it prints are the ones the
 * API sent for the whole filtered set, never a sum of the rows it happens to be showing. A
 * page of rows is a subset, so recomputing would quietly disagree with the API the moment
 * there was more than one page - see ADR-0205.
 */
describe('OrganizerReports', () => {
  const url = `${environment.apiBaseUrl}/api/events/reports`;

  let fixture: ComponentFixture<OrganizerReports>;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OrganizerReports],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(OrganizerReports);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function row(overrides: Partial<EventReportRow> = {}): EventReportRow {
    return {
      eventId: overrides.eventId ?? 'e1',
      title: 'Half Sold Workshop',
      status: 'Completed',
      startDate: '2026-10-15T09:00:00+00:00',
      capacity: 100,
      seatsTaken: 50,
      checkedIn: 50,
      cancelledTickets: 3,
      fillRate: 50,
      turnoutRate: 100,
      feedbackCount: 2,
      averageRating: 4.5,
      ...overrides,
    };
  }

  function totals(overrides: Partial<OrganizerReportTotals> = {}): OrganizerReportTotals {
    return {
      eventCount: 1,
      capacity: 100,
      seatsTaken: 50,
      checkedIn: 50,
      cancelledTickets: 3,
      fillRate: 50,
      turnoutRate: 100,
      feedbackCount: 2,
      averageRating: 4.5,
      ...overrides,
    };
  }

  /** Answers the load the component fires on creation, then renders. */
  function load(body: Partial<OrganizerReport> = {}): void {
    fixture.detectChanges();

    http.expectOne((r) => r.url === url).flush({
      items: body.items ?? [row()],
      page: body.page ?? 1,
      pageSize: body.pageSize ?? 20,
      totalCount: body.totalCount ?? 1,
      totalPages: body.totalPages ?? 1,
      hasPrevious: body.hasPrevious ?? false,
      hasNext: body.hasNext ?? false,
      totals: body.totals ?? totals(),
    });

    fixture.detectChanges();
  }

  function text(selector: string): string {
    return (fixture.nativeElement.querySelector(selector)?.textContent ?? '').replace(/\s+/g, ' ');
  }

  function cells(): string[] {
    return Array.from(
      fixture.nativeElement.querySelectorAll('tbody tr td') as NodeListOf<HTMLElement>,
    ).map((cell) => cell.textContent?.trim() ?? '');
  }

  it('asks the report endpoint on load', () => {
    fixture.detectChanges();

    const request = http.expectOne((r) => r.url === url);

    expect(request.request.method).toBe('GET');
    request.flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, hasPrevious: false, hasNext: false, totals: totals({ eventCount: 0 }) });
  });

  it('shows fill and turnout as two different numbers', () => {
    load();

    // 50% of the room claimed, and all of those people came.
    expect(cells()).toContain('50%');
    expect(cells()).toContain('100%');
  });

  it('prints the totals the API sent rather than summing the visible rows', () => {
    // One row on the page, but the filters matched three events. A screen that added up
    // what it could see would say 100 seats; the API says 300.
    load({
      items: [row()],
      pageSize: 1,
      totalCount: 3,
      totalPages: 3,
      hasNext: true,
      totals: totals({ eventCount: 3, capacity: 300, seatsTaken: 150, checkedIn: 90, fillRate: 50, turnoutRate: 60 }),
    });

    const summary = text('.report__totals');

    expect(summary).toContain('All 3 matching events');
    expect(summary).toContain('300');
    expect(summary).toContain('60%');
  });

  it('shows a dash rather than a zero score when nobody has rated an event', () => {
    // The scale starts at 1, so 0.00 would read as the worst possible score.
    load({ items: [row({ feedbackCount: 0, averageRating: 0 })] });

    expect(cells()).toContain('—');
    expect(cells()).not.toContain('0.00 (0)');
  });

  it('sends the status filter to the API', () => {
    load();

    fixture.nativeElement.querySelector('#report-status').value = 'Completed';
    fixture.nativeElement.querySelector('#report-status').dispatchEvent(new Event('change'));

    const request = http.expectOne((r) => r.url === url && r.params.get('status') === 'Completed');

    request.flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, hasPrevious: false, hasNext: false, totals: totals({ eventCount: 0 }) });
  });

  it('says so when the report cannot be loaded', () => {
    fixture.detectChanges();

    http
      .expectOne((r) => r.url === url)
      .flush({ detail: 'nope' }, { status: 500, statusText: 'Server Error' });

    fixture.detectChanges();

    expect(text('.note--error')).toContain('could not be loaded');
  });
});
