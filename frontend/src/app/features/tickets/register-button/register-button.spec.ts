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
const TICKET_ID_2 = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5d';
const REGISTER_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/tickets`;
const WAITLIST_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/waitlist`;

describe('RegisterButton', () => {
  let fixture: ComponentFixture<RegisterButton>;
  let http: HttpTestingController;

  const buttons = (): HTMLButtonElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('button'));
  const buttonNamed = (text: string): HTMLButtonElement | undefined =>
    buttons().find((b) => b.textContent?.includes(text));
  const errorText = (): string | null =>
    fixture.nativeElement.querySelector('.register-button__error')?.textContent ?? null;
  const noteText = (): string | null =>
    fixture.nativeElement.querySelector('.register-button__note')?.textContent ?? null;
  const attendeeCards = (): HTMLElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.register-button__attendee'));

  function fillName(card: HTMLElement, firstName: string, surname: string): void {
    const first = card.querySelector<HTMLInputElement>('input[formControlName="firstName"]')!;
    const last = card.querySelector<HTMLInputElement>('input[formControlName="surname"]')!;
    first.value = firstName;
    first.dispatchEvent(new Event('input'));
    last.value = surname;
    last.dispatchEvent(new Event('input'));
  }

  async function openFormAndFillFirstAttendee(): Promise<void> {
    buttonNamed('Register')!.click();
    await fixture.whenStable();

    fillName(attendeeCards()[0], 'Pat', 'Participant');
    await fixture.whenStable();
  }

  async function registerAndRefuseAsFullyBooked(): Promise<void> {
    await openFormAndFillFirstAttendee();

    buttonNamed('Confirm registration')!.click();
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

  it('opens a form for one attendee, collecting only the name by default', async () => {
    buttonNamed('Register')!.click();
    await fixture.whenStable();

    expect(attendeeCards().length).toBe(1);
    expect(buttonNamed('Confirm registration')).toBeDefined();
  });

  it('registers one attendee and navigates straight to their ticket', async () => {
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    await openFormAndFillFirstAttendee();
    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    const request = http.expectOne(REGISTER_URL);
    expect(request.request.method).toBe('POST');
    expect(request.request.body.attendees).toEqual([
      { firstName: 'Pat', surname: 'Participant', dateOfBirth: null, gender: null, nationality: null, idNumber: null },
    ]);
    request.flush([{ id: TICKET_ID }]);
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/tickets', TICKET_ID]);
    expect(errorText()).toBeNull();
  });

  it('a party of several goes to My tickets instead of any one ticket', async () => {
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    await openFormAndFillFirstAttendee();
    buttonNamed('Add another person')!.click();
    await fixture.whenStable();
    fillName(attendeeCards()[1], 'Alex', 'Friend');
    await fixture.whenStable();

    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    const request = http.expectOne(REGISTER_URL);
    expect(request.request.body.attendees).toHaveLength(2);
    request.flush([{ id: TICKET_ID }, { id: TICKET_ID_2 }]);
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/tickets/mine']);
  });

  it('will not submit an attendee missing a required name', async () => {
    buttonNamed('Register')!.click();
    await fixture.whenStable();

    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http.expectNone(REGISTER_URL);
    expect(
      fixture.nativeElement.querySelectorAll('.register-button__field-error').length,
    ).toBeGreaterThan(0);
  });

  it('removing a person drops their card, but not the last one', async () => {
    await openFormAndFillFirstAttendee();
    buttonNamed('Add another person')!.click();
    await fixture.whenStable();

    expect(attendeeCards().length).toBe(2);
    expect(buttonNamed('Remove this person')).toBeDefined();

    buttonNamed('Remove this person')!.click();
    await fixture.whenStable();

    expect(attendeeCards().length).toBe(1);
    expect(buttonNamed('Remove this person')).toBeUndefined();
  });

  it('cancelling the form drops what was typed and goes back to the button', async () => {
    await openFormAndFillFirstAttendee();

    buttonNamed('Cancel')!.click();
    await fixture.whenStable();

    expect(buttonNamed('Register')).toBeDefined();
    expect(attendeeCards().length).toBe(0);

    buttonNamed('Register')!.click();
    await fixture.whenStable();
    const first = attendeeCards()[0].querySelector<HTMLInputElement>(
      'input[formControlName="firstName"]',
    )!;
    expect(first.value).toBe('');
  });

  it('only asks for the fields this event actually collects', async () => {
    fixture.componentRef.setInput('requiredAttendeeFields', ['FirstName', 'Surname', 'Gender', 'Nationality']);
    await fixture.whenStable();

    buttonNamed('Register')!.click();
    await fixture.whenStable();

    const card = attendeeCards()[0];
    expect(card.querySelector('select[formControlName="gender"]')).not.toBeNull();
    expect(card.querySelector('select[formControlName="nationality"]')).not.toBeNull();
    expect(card.querySelector('input[formControlName="dateOfBirth"]')).toBeNull();
    expect(card.querySelector('input[formControlName="idNumber"]')).toBeNull();
  });

  it("shows the backend's reason when registration is refused", async () => {
    await registerAndRefuseAsFullyBooked();

    expect(errorText()).toContain('This event is fully booked.');
  });

  it('falls back to a generic message when the server gives no reason', async () => {
    await openFormAndFillFirstAttendee();
    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http.expectOne(REGISTER_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(errorText()).toContain('Registration failed');
  });

  // --- the waitlist offer, once the event is genuinely full -----------------------------

  it('offers the waitlist only when the refusal was "fully booked"', async () => {
    await openFormAndFillFirstAttendee();
    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http
      .expectOne(REGISTER_URL)
      .flush(
        { detail: 'The party would pass the ten-ticket cap for this participant at this event.' },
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
