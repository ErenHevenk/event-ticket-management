import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../../environments/environment';
import { RegisterButton } from './register-button';

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const TICKET_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';
const REGISTER_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/tickets`;
const WAITLIST_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/waitlist`;

describe('RegisterButton', () => {
  let fixture: ComponentFixture<RegisterButton>;
  let http: HttpTestingController;

  const buttons = (): HTMLButtonElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('button'));
  const button = (): HTMLButtonElement => buttons()[0];
  const buttonNamed = (text: string): HTMLButtonElement | undefined =>
    buttons().find((b) => b.textContent?.includes(text));
  const errorText = (): string | null =>
    fixture.nativeElement.querySelector('.register-button__error')?.textContent ?? null;
  const noteText = (): string | null =>
    fixture.nativeElement.querySelector('.register-button__note')?.textContent ?? null;

  async function registerAndRefuseAsFullyBooked(): Promise<void> {
    button().click();
    await fixture.whenStable();

    http
      .expectOne(REGISTER_URL)
      .flush({ detail: 'This event is fully booked.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RegisterButton);
    fixture.componentRef.setInput('eventId', EVENT_ID);
    await fixture.whenStable();
  });

  it('registers and navigates to the new ticket', async () => {
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    button().click();
    await fixture.whenStable();

    const request = http.expectOne(REGISTER_URL);
    expect(request.request.method).toBe('POST');
    request.flush({ id: TICKET_ID });
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/tickets', TICKET_ID]);
    expect(errorText()).toBeNull();
  });

  it("shows the backend's reason when registration is refused", async () => {
    await registerAndRefuseAsFullyBooked();

    expect(errorText()).toContain('This event is fully booked.');
  });

  it('falls back to a generic message when the server gives no reason', async () => {
    button().click();
    await fixture.whenStable();

    http.expectOne(REGISTER_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(errorText()).toContain('Registration failed');
  });

  // --- the waitlist offer, once the event is genuinely full -----------------------------

  it('offers the waitlist only when the refusal was "fully booked"', async () => {
    button().click();
    await fixture.whenStable();

    http
      .expectOne(REGISTER_URL)
      .flush(
        { detail: 'You already have a ticket for this event.' },
        { status: 409, statusText: 'Conflict' },
      );
    await fixture.whenStable();

    expect(buttonNamed('Join waitlist instead')).toBeUndefined();
  });

  it('joining the waitlist shows the position and a way to leave', async () => {
    await registerAndRefuseAsFullyBooked();

    buttonNamed('Join waitlist instead')!.click();
    await fixture.whenStable();

    http
      .expectOne(WAITLIST_URL)
      .flush({ eventId: EVENT_ID, eventTitle: 'x', eventStartDate: 'x', position: 3, createdDate: 'x' });
    await fixture.whenStable();

    expect(noteText()).toContain('position 3');
    expect(buttonNamed('Leave waitlist')).toBeDefined();
    expect(buttonNamed('Register')).toBeUndefined();
  });

  it('leaving the waitlist returns to the register button', async () => {
    await registerAndRefuseAsFullyBooked();

    buttonNamed('Join waitlist instead')!.click();
    await fixture.whenStable();
    http
      .expectOne(WAITLIST_URL)
      .flush({ eventId: EVENT_ID, eventTitle: 'x', eventStartDate: 'x', position: 1, createdDate: 'x' });
    await fixture.whenStable();

    buttonNamed('Leave waitlist')!.click();
    await fixture.whenStable();
    http.expectOne({ url: WAITLIST_URL, method: 'DELETE' }).flush(null);
    await fixture.whenStable();

    expect(noteText()).toBeNull();
    expect(buttonNamed('Register')).toBeDefined();
  });
});
