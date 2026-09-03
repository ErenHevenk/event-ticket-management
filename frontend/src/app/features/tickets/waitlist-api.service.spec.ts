import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { WaitlistApiService } from './waitlist-api.service';

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';

describe('WaitlistApiService', () => {
  let service: WaitlistApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    service = TestBed.inject(WaitlistApiService);
    http = TestBed.inject(HttpTestingController);
  });

  it('posts to the event to join its waitlist', () => {
    service.join(EVENT_ID).subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/events/${EVENT_ID}/waitlist`);
    expect(request.request.method).toBe('POST');
    request.flush({});
  });

  it("gets the caller's own waitlist entries", () => {
    service.mine().subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/waitlist/mine`);
    expect(request.request.method).toBe('GET');
    request.flush([]);
  });

  it('deletes the entry to leave a waitlist', () => {
    service.leave(EVENT_ID).subscribe();

    const request = http.expectOne(`${environment.apiBaseUrl}/api/events/${EVENT_ID}/waitlist`);
    expect(request.request.method).toBe('DELETE');
    request.flush(null);
  });
});
