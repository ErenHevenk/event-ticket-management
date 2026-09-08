import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../environments/environment';
import { TranslationService } from '../../core/i18n/translation.service';
import { StaffCheckIn } from './staff-check-in';

vi.mock('html5-qrcode', () => ({
  Html5Qrcode: class {
    isScanning = false;
    start(): Promise<void> {
      return Promise.reject(new Error('Requested device not found'));
    }
    stop(): Promise<void> {
      return Promise.resolve();
    }
  },
}));

const CHECK_IN_URL = `${environment.apiBaseUrl}/api/check-ins`;

describe('StaffCheckIn', () => {
  let fixture: ComponentFixture<StaffCheckIn>;
  let http: HttpTestingController;

  const text = (): string => (fixture.nativeElement.textContent ?? '').replace(/\s+/g, ' ');
  const admission = (): HTMLElement | null => fixture.nativeElement.querySelector('.admission');
  const admittedName = (): string =>
    fixture.nativeElement.querySelector('.admission__name')?.textContent?.trim() ?? '';

  async function typeCode(code: string): Promise<void> {
    const box: HTMLInputElement = fixture.nativeElement.querySelector('#ticket-code');
    box.value = code;
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function admit(): Promise<void> {
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(StaffCheckIn);
    TestBed.inject(TranslationService).setLanguage('en');
    fixture.detectChanges();
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('covers the camera with the admitted name, not a quiet banner', async () => {
    await typeCode('qr-token');
    await admit();

    http.expectOne(CHECK_IN_URL).flush({
      id: 'c1',
      ticketId: 't1',
      eventId: 'e1',
      eventTitle: 'Demo Check-in Event',
      ticketNumber: 'TCK-1001',
      participantName: 'Ada Lovelace',
      checkedInDate: '2026-09-03T08:01:00+00:00',
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const panel = admission();

    expect(panel).not.toBeNull();
    expect(panel?.classList.contains('admission--ok')).toBe(true);
    expect(panel?.getAttribute('role')).toBe('status');
    expect(admittedName()).toBe('Ada Lovelace');
    expect(text()).toContain('Check-in completed');
    expect(text()).toContain('TCK-1001');
    expect(panel?.querySelector('.admission__headline .admission__tick')).not.toBeNull();
    // The old banner lived above the camera as .flash; the name has to be on the overlay
    // that covers the reader, or staff looking at the QR box still miss it.
    expect(fixture.nativeElement.querySelector('.flash')).toBeNull();
    expect(panel?.closest('.door__stage')).not.toBeNull();
  });

  it('renders the door copy in the chosen language', async () => {
    TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Giriş kontrolü');
    expect(text()).toContain('Bilet QR kodunu tarayın');
  });

  it('puts the typed-code form forward when the camera is missing', async () => {
    fixture.detectChanges();
    await fixture.whenStable();

    const form: HTMLElement = fixture.nativeElement.querySelector('.door__manual');

    expect(form.classList.contains('door__manual--focus')).toBe(true);
    expect(text()).toContain('Type the ticket number or QR token to admit the holder.');
    expect(fixture.nativeElement.querySelector('.door__stage--idle')).not.toBeNull();
  });

  it('covers the camera when a ticket is refused', async () => {
    await typeCode('already-used');
    await admit();

    http.expectOne(CHECK_IN_URL).flush(
      { detail: 'This ticket has already been checked in.', errorCode: 'TICKET_ALREADY_CHECKED_IN' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    const panel = admission();

    expect(panel?.classList.contains('admission--bad')).toBe(true);
    expect(panel?.getAttribute('role')).toBe('alert');
    expect(text()).toContain('Already checked in');
    expect(admittedName()).toBe('');
  });
});
