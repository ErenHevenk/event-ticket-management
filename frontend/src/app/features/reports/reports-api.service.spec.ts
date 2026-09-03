import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { ReportsApiService } from './reports-api.service';

describe('ReportsApiService', () => {
  let service: ReportsApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting()],
    });

    service = TestBed.inject(ReportsApiService);
    http = TestBed.inject(HttpTestingController);
  });

  it('gets the report for the caller', () => {
    service.report().subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/organizer-reports`);
    expect(request.request.method).toBe('GET');
    request.flush({
      totalEvents: 0,
      totalTicketsIssued: 0,
      totalCheckedIn: 0,
      totalCapacity: 0,
      overallOccupancyRatePercentage: 0,
      averageRating: null,
      totalFeedbackCount: 0,
      events: [],
    });
  });
});
