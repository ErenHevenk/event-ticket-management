import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { OrganizerReports } from './organizer-reports';

const REPORT_URL = `${environment.apiBaseUrl}/api/organizer-reports`;

describe('OrganizerReports', () => {
  let fixture: ComponentFixture<OrganizerReports>;
  let http: HttpTestingController;

  const text = () => (fixture.nativeElement as HTMLElement).textContent ?? '';
  const rows = () => (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr');

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting()],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OrganizerReports);
  });

  it('shows a loading message while the request is in flight', async () => {
    await fixture.whenStable();

    expect(text()).toContain('Loading');
    http.expectOne(REPORT_URL);
  });

  it('shows the overview, the weighted feedback average, and a per-event table', async () => {
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush({
      totalEvents: 2,
      totalTicketsIssued: 12,
      totalCheckedIn: 5,
      averageOccupancyRatePercentage: 41.7,
      averageRating: 4.25,
      totalFeedbackCount: 4,
      events: [
        {
          eventId: 'a',
          eventTitle: 'Angular Meetup',
          status: 'Completed',
          capacity: 20,
          ticketsIssued: 10,
          checkedInCount: 5,
          occupancyRatePercentage: 25,
          averageRating: 4.25,
          feedbackCount: 4,
        },
        {
          eventId: 'b',
          eventTitle: 'Just Announced',
          status: 'Draft',
          capacity: 30,
          ticketsIssued: 0,
          checkedInCount: 0,
          occupancyRatePercentage: 0,
          averageRating: null,
          feedbackCount: 0,
        },
      ],
    });
    await fixture.whenStable();

    expect(text()).toContain('12'); // tickets issued
    expect(text()).toContain('5'); // checked in
    expect(text()).toContain('41.7'); // average occupancy
    expect(text()).toContain('4.25'); // weighted average rating - the overview number
    expect(rows().length).toBe(2);
    expect(rows()[1].textContent).toContain('No reviews yet');
  });

  it('says so when the caller has not created an event yet', async () => {
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush({
      totalEvents: 0,
      totalTicketsIssued: 0,
      totalCheckedIn: 0,
      averageOccupancyRatePercentage: 0,
      averageRating: 0,
      totalFeedbackCount: 0,
      events: [],
    });
    await fixture.whenStable();

    expect(text()).toContain('You have not created an event yet');
  });

  it('offers a retry when the report fails to load', async () => {
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('could not be loaded');

    const retry = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    retry.click();
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush({
      totalEvents: 0,
      totalTicketsIssued: 0,
      totalCheckedIn: 0,
      averageOccupancyRatePercentage: 0,
      averageRating: 0,
      totalFeedbackCount: 0,
      events: [],
    });
    await fixture.whenStable();

    expect(text()).toContain('You have not created an event yet');
  });
});
