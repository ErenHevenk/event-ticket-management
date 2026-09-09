import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { beforeEach, afterEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TranslationService } from '../../../core/i18n/translation.service';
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

    // Persisted, so a test that changes it would otherwise decide what the next one sees.
    TestBed.inject(TranslationService).setLanguage('en');
  });

  afterEach(() => {
    TestBed.inject(TranslationService).setLanguage('en');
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
      totalCapacity: 20,
      overallOccupancyRatePercentage: 41.7,
      averageRating: 4.25,
      totalFeedbackCount: 4,
      totalGrossRevenue: 0,
      categories: [
        { categoryId: 'c', categoryName: 'Software', categorySlug: null, ticketsSold: 12, grossRevenue: 0 },
      ],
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
          grossRevenue: 0,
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
          grossRevenue: 0,
        },
      ],
    });
    await fixture.whenStable();

    expect(text()).toContain('12'); // tickets issued
    expect(text()).toContain('5'); // checked in
    expect(text()).toContain('20'); // capacity - the Draft's 30 is not in this figure
    expect(text()).toContain('41.7'); // average occupancy
    expect(text()).toContain('4.25'); // weighted average rating - the overview number
    expect(text()).toContain('0.00 ₺');
    expect(text()).toContain('Software');
    expect(rows().length).toBe(3); // one category row + two event rows
    expect(rows()[2].textContent).toContain('No reviews yet');
  });

  it('says no feedback yet when there are events but none have been reviewed', async () => {
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush({
      totalEvents: 1,
      totalTicketsIssued: 3,
      totalCheckedIn: 0,
      totalCapacity: 20,
      overallOccupancyRatePercentage: 0,
      averageRating: null,
      totalFeedbackCount: 0,
      totalGrossRevenue: 0,
      categories: [{ categoryId: 'c', categoryName: 'Software', categorySlug: null, ticketsSold: 3, grossRevenue: 0 }],
      events: [
        {
          eventId: 'a',
          eventTitle: 'Angular Meetup',
          status: 'Published',
          capacity: 20,
          ticketsIssued: 3,
          checkedInCount: 0,
          occupancyRatePercentage: 0,
          averageRating: null,
          feedbackCount: 0,
          grossRevenue: 0,
        },
      ],
    });
    await fixture.whenStable();

    // Not the empty-state message - there is an event, it just has no reviews yet.
    expect(text()).not.toContain('You have not created an event yet');
    expect(text()).toContain('No feedback yet across any of your events');
  });

  it('says so when the caller has not created an event yet', async () => {
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush({
      totalEvents: 0,
      totalTicketsIssued: 0,
      totalCheckedIn: 0,
      totalCapacity: 0,
      overallOccupancyRatePercentage: 0,
      averageRating: null,
      totalFeedbackCount: 0,
      totalGrossRevenue: 0,
      categories: [],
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
      totalCapacity: 0,
      overallOccupancyRatePercentage: 0,
      averageRating: null,
      totalFeedbackCount: 0,
      totalGrossRevenue: 0,
      categories: [],
      events: [],
    });
    await fixture.whenStable();

    expect(text()).toContain('You have not created an event yet');
  });

  it('translates the category, so the table agrees with the rest of the product', async () => {
    // ADR-0208. The list card says Sinema; without this the report table says Cinema.
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush({
      totalEvents: 1,
      totalTicketsIssued: 3,
      totalCheckedIn: 0,
      totalCapacity: 20,
      overallOccupancyRatePercentage: 0,
      averageRating: null,
      totalFeedbackCount: 0,
      totalGrossRevenue: 0,
      categories: [
        { categoryId: 'c', categoryName: 'Cinema', categorySlug: 'cinema', ticketsSold: 3, grossRevenue: 0 },
      ],
      events: [
        {
          eventId: 'a',
          eventTitle: 'Istanbul Film Night',
          status: 'Published',
          capacity: 20,
          ticketsIssued: 3,
          checkedInCount: 0,
          occupancyRatePercentage: 0,
          averageRating: null,
          feedbackCount: 0,
          grossRevenue: 0,
        },
      ],
    });
    await fixture.whenStable();

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Sinema');
    expect(text()).not.toContain('Cinema');
  });

  it('shows an Admin-added category exactly as it was typed', async () => {
    await fixture.whenStable();

    http.expectOne(REPORT_URL).flush({
      totalEvents: 1,
      totalTicketsIssued: 3,
      totalCheckedIn: 0,
      totalCapacity: 20,
      overallOccupancyRatePercentage: 0,
      averageRating: null,
      totalFeedbackCount: 0,
      totalGrossRevenue: 0,
      categories: [
        {
          categoryId: 'c',
          categoryName: 'Yoga on the roof',
          categorySlug: null,
          ticketsSold: 3,
          grossRevenue: 0,
        },
      ],
      events: [
        {
          eventId: 'a',
          eventTitle: 'Evening stretch',
          status: 'Published',
          capacity: 20,
          ticketsIssued: 3,
          checkedInCount: 0,
          occupancyRatePercentage: 0,
          averageRating: null,
          feedbackCount: 0,
          grossRevenue: 0,
        },
      ],
    });
    await fixture.whenStable();

    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Yoga on the roof');
  });
});
