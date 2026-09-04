import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { EventHubService } from '../../core/realtime/event-hub.service';
import { TranslationService } from '../../core/i18n/translation.service';
import { LiveDashboard } from './live-dashboard';

const EVENT_ID = '01a06218-b928-7bc2-8018-50511965e057';
const DASHBOARD_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/dashboard`;
const DISTRIBUTIONS_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/dashboard/distributions`;

describe('LiveDashboard', () => {
  let fixture: ComponentFixture<LiveDashboard>;
  let http: HttpTestingController;

  const text = (): string => (fixture.nativeElement.textContent ?? '').replace(/\s+/g, ' ');

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: EventHubService,
          useValue: {
            connected: signal(true),
            joinEvent: () => Promise.resolve(),
            leaveEvent: () => Promise.resolve(),
            on: () => () => undefined,
          },
        },
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(LiveDashboard);
    fixture.componentRef.setInput('eventId', EVENT_ID);
    TestBed.inject(TranslationService).setLanguage('en');
    fixture.detectChanges();
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('says occupancy is checked in over capacity, the door figure', async () => {
    http.expectOne(DASHBOARD_URL).flush({
      eventId: EVENT_ID,
      eventTitle: 'Demo Check-in Event',
      totalCapacity: 50,
      totalTicketsIssued: 20,
      checkedInCount: 5,
      remainingAttendees: 15,
      occupancyRatePercentage: 10,
      recentCheckIns: [],
    });
    http.expectOne(DISTRIBUTIONS_URL).flush({ eventId: EVENT_ID, charts: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('Occupancy');
    expect(text()).toContain('10%');
    expect(text()).toContain('checked in over capacity');
    expect(fixture.nativeElement.querySelector('app-distribution-charts')).toBeNull();
  });

  it('puts the pies between the counters and recent check-ins when the event collected some', async () => {
    http.expectOne(DASHBOARD_URL).flush({
      eventId: EVENT_ID,
      eventTitle: 'Demo Check-in Event',
      totalCapacity: 50,
      totalTicketsIssued: 20,
      checkedInCount: 5,
      remainingAttendees: 15,
      occupancyRatePercentage: 10,
      recentCheckIns: [],
    });
    http.expectOne(DISTRIBUTIONS_URL).flush({
      eventId: EVENT_ID,
      charts: [
        {
          metric: 'Gender',
          title: 'Gender',
          slices: [{ key: 'Female', label: 'Female', count: 4 }],
        },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const html = fixture.nativeElement.innerHTML as string;
    const cardsAt = html.indexOf('dash__cards');
    const distAt = html.indexOf('app-distribution-charts');
    const feedAt = html.indexOf('feed');
    expect(distAt).toBeGreaterThan(cardsAt);
    expect(feedAt).toBeGreaterThan(distAt);
    expect(text()).toContain('Gender');
    expect(text()).toContain('As of this page load');
  });

  it('keeps the counters when distributions fail to load', async () => {
    http.expectOne(DASHBOARD_URL).flush({
      eventId: EVENT_ID,
      eventTitle: 'Demo Check-in Event',
      totalCapacity: 50,
      totalTicketsIssued: 20,
      checkedInCount: 5,
      remainingAttendees: 15,
      occupancyRatePercentage: 10,
      recentCheckIns: [],
    });
    http.expectOne(DISTRIBUTIONS_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('Occupancy');
    expect(fixture.nativeElement.querySelector('app-distribution-charts')).toBeNull();
  });

  it('renders the door counters in the chosen language', async () => {
    http.expectOne(DASHBOARD_URL).flush({
      eventId: EVENT_ID,
      eventTitle: 'Demo Check-in Event',
      totalCapacity: 50,
      totalTicketsIssued: 20,
      checkedInCount: 5,
      remainingAttendees: 15,
      occupancyRatePercentage: 10,
      recentCheckIns: [],
    });
    http.expectOne(DISTRIBUTIONS_URL).flush({ eventId: EVENT_ID, charts: [] });
    await fixture.whenStable();
    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();

    expect(text()).toContain('Doluluk');
    expect(text()).toContain('kapasiteye göre giriş yapanlar');
  });
});
