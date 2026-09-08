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
const REVENUE_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/dashboard/revenue`;

const DOOR = {
  eventId: EVENT_ID,
  eventTitle: 'Demo Check-in Event',
  totalCapacity: 50,
  totalTicketsIssued: 20,
  checkedInCount: 5,
  remainingAttendees: 15,
  occupancyRatePercentage: 10,
  recentCheckIns: [],
};

describe('LiveDashboard', () => {
  let fixture: ComponentFixture<LiveDashboard>;
  let http: HttpTestingController;

  const text = (): string => (fixture.nativeElement.textContent ?? '').replace(/\s+/g, ' ');

  const flushDoor = (charts: object = { eventId: EVENT_ID, charts: [] }): void => {
    http.expectOne(DASHBOARD_URL).flush(DOOR);
    http.expectOne(DISTRIBUTIONS_URL).flush(charts);
    http.expectOne(REVENUE_URL).flush({ eventId: EVENT_ID, ticketsSold: 20, grossRevenue: 0 });
  };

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
    flushDoor();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('Occupancy');
    expect(text()).toContain('10%');
    expect(text()).toContain('checked in over capacity');
    expect(fixture.nativeElement.querySelector('app-distribution-charts')).toBeNull();
  });

  it('puts the pies between the counters and recent check-ins when the event collected some', async () => {
    flushDoor({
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
    http.expectOne(DASHBOARD_URL).flush(DOOR);
    http.expectOne(DISTRIBUTIONS_URL).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne(REVENUE_URL).flush({ eventId: EVENT_ID, ticketsSold: 20, grossRevenue: 0 });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('Occupancy');
    expect(fixture.nativeElement.querySelector('app-distribution-charts')).toBeNull();
  });

  it('keeps the counters when revenue fails to load, and does not pretend the event is free', async () => {
    http.expectOne(DASHBOARD_URL).flush(DOOR);
    http.expectOne(DISTRIBUTIONS_URL).flush({ eventId: EVENT_ID, charts: [] });
    http.expectOne(REVENUE_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('Occupancy');
    expect(text()).not.toContain('Tickets sold');
    expect(text()).not.toContain('0.00 ₺');
  });

  it('shows tickets sold and 0.00 as a real free-event figure, not an empty card', async () => {
    flushDoor();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('Tickets sold');
    expect(text()).toContain('20');
    expect(text()).toContain('Gross');
    expect(text()).toContain('0.00 ₺');
    expect(text()).toContain('As of this page load');
  });

  it('renders the door counters in the chosen language', async () => {
    flushDoor();
    await fixture.whenStable();
    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Doluluk');
    expect(text()).toContain('kapasiteye göre giriş yapanlar');
    expect(text()).toContain('Hasılat');
    expect(text()).toContain('0,00 ₺');
  });
});
