import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { EventHubService } from '../../core/realtime/event-hub.service';
import { LiveDashboard } from './live-dashboard';

const EVENT_ID = '01a06218-b928-7bc2-8018-50511965e057';
const DASHBOARD_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/dashboard`;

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
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text()).toContain('Occupancy');
    expect(text()).toContain('10%');
    expect(text()).toContain('checked in over capacity');
  });
});
