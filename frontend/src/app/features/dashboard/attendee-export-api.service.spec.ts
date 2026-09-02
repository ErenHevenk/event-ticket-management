import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { firstValueFrom } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { AttendeeExportApiService, parseFileName } from './attendee-export-api.service';

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const EXPORT_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/attendees/export`;

describe('parseFileName', () => {
  it('reads a quoted filename out of Content-Disposition', () => {
    expect(parseFileName('attachment; filename="attendees-demo.csv"')).toBe('attendees-demo.csv');
  });

  it('reads an unquoted filename too', () => {
    expect(parseFileName('attachment; filename=attendees-demo.csv')).toBe('attendees-demo.csv');
  });

  it('falls back to a default name when the header is missing', () => {
    expect(parseFileName(null)).toBe('attendees.csv');
  });

  it('falls back to a default name when the header has no filename', () => {
    expect(parseFileName('attachment')).toBe('attendees.csv');
  });
});

describe('AttendeeExportApiService', () => {
  let service: AttendeeExportApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting()],
    });

    service = TestBed.inject(AttendeeExportApiService);
    http = TestBed.inject(HttpTestingController);
  });

  it('gets the CSV as a blob, named from Content-Disposition', async () => {
    const promise = firstValueFrom(service.export(EVENT_ID));

    const request = http.expectOne(EXPORT_URL);
    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');

    const csv = new Blob(['a,b\r\n'], { type: 'text/csv' });
    request.flush(csv, {
      headers: { 'Content-Disposition': 'attachment; filename="attendees-demo.csv"' },
    });

    const result = await promise;
    expect(result.blob).toBe(csv);
    expect(result.fileName).toBe('attendees-demo.csv');
  });

  it('reads the reason out of the error blob rather than failing to parse it', async () => {
    const promise = firstValueFrom(service.export(EVENT_ID));

    const problem = new Blob([JSON.stringify({ detail: 'No such event.' })], {
      type: 'application/problem+json',
    });
    http.expectOne(EXPORT_URL).flush(problem, { status: 404, statusText: 'Not Found' });

    await expect(promise).rejects.toBe('No such event.');
  });

  it('falls back to a generic message when the error blob has no reason', async () => {
    const promise = firstValueFrom(service.export(EVENT_ID));

    http.expectOne(EXPORT_URL).flush(new Blob([]), { status: 500, statusText: 'Server Error' });

    await expect(promise).rejects.toContain('could not be exported');
  });
});
