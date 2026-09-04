import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../../environments/environment';
import { TranslationService } from '../../../core/i18n/translation.service';
import { ExportAttendeesButton } from './export-attendees-button';

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const EXPORT_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/attendees/export`;

/**
 * `Blob.text()` (read inside the service's error handling) resolves on its own timer, not one
 * `whenStable()` tracks in zoneless mode - a plain macrotask tick is what actually lets it settle
 * before the next assertion.
 */
const flushBlobRead = () => new Promise((resolve) => setTimeout(resolve, 0));

describe('ExportAttendeesButton', () => {
  let fixture: ComponentFixture<ExportAttendeesButton>;
  let http: HttpTestingController;

  const button = (): HTMLButtonElement => fixture.nativeElement.querySelector('button');
  const errorText = (): string | null =>
    fixture.nativeElement.querySelector('.export-attendees-button__error')?.textContent ?? null;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting()],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ExportAttendeesButton);
    fixture.componentRef.setInput('eventId', EVENT_ID);
    TestBed.inject(TranslationService).setLanguage('en');
    await fixture.whenStable();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('downloads the file the server sends, named from Content-Disposition', async () => {
    const createObjectUrl = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:mock');
    const revokeObjectUrl = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {});
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});

    button().click();
    await fixture.whenStable();

    const request = http.expectOne(EXPORT_URL);
    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');

    const csv = new Blob(['Ticket number,Name\r\n'], { type: 'text/csv' });
    request.flush(csv, {
      headers: { 'Content-Disposition': 'attachment; filename="attendees-demo.csv"' },
    });
    await fixture.whenStable();

    expect(createObjectUrl).toHaveBeenCalledWith(csv);
    expect(click).toHaveBeenCalled();
    expect(revokeObjectUrl).toHaveBeenCalledWith('blob:mock');
    expect(errorText()).toBeNull();
  });

  it("shows the backend's reason when the export is refused, reading it out of the error blob", async () => {
    button().click();
    await fixture.whenStable();

    const problem = new Blob([JSON.stringify({ detail: 'You can only export attendees for your own events.' })], {
      type: 'application/problem+json',
    });
    http.expectOne(EXPORT_URL).flush(problem, { status: 403, statusText: 'Forbidden' });
    await flushBlobRead();
    await fixture.whenStable();

    expect(errorText()).toContain('You can only export attendees for your own events.');
  });

  it('falls back to a generic message when the server gives no reason', async () => {
    button().click();
    await fixture.whenStable();

    http.expectOne(EXPORT_URL).flush(new Blob([]), { status: 500, statusText: 'Server Error' });
    await flushBlobRead();
    await fixture.whenStable();

    expect(errorText()).toContain('could not be exported');
  });
});
