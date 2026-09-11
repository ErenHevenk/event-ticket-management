import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { beforeEach, afterEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../../environments/environment';
import { CurrentUserProfile } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { RegisterButton, profileDateInputValue, splitProfileName } from './register-button';

const EVENT_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b';
const TICKET_ID = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c';
const TICKET_ID_2 = '0199a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5d';
const REGISTER_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/tickets`;
const WAITLIST_URL = `${environment.apiBaseUrl}/api/events/${EVENT_ID}/waitlist`;
const ME_URL = `${environment.apiBaseUrl}/api/auth/me`;
const MINE_URL = `${environment.apiBaseUrl}/api/tickets/mine`;

const PROFILE: CurrentUserProfile = {
  id: 'user-1',
  name: 'Pat Participant',
  email: 'pat@eventticket.local',
  role: 'Participant',
  createdDate: '2026-01-15T00:00:00Z',
  dateOfBirth: '1995-06-01',
  gender: 'PreferNotToSay',
  nationality: 'Turkiye',
  nationalIdNumberMasked: '•••• 8901',
  isProfileComplete: true,
};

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

  function fillDateOfBirth(card: HTMLElement, value: string): void {
    const input = card.querySelector<HTMLInputElement>('input[formControlName="dateOfBirth"]')!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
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
      .flush(
        { detail: 'This event is fully booked.', errorCode: 'FULLY_BOOKED' },
        { status: 409, statusText: 'Conflict' },
      );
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

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('opens a form for one attendee, collecting only the name by default', async () => {
    buttonNamed('Register')!.click();
    await fixture.whenStable();

    expect(attendeeCards().length).toBe(1);
    expect(attendeeCards()[0].querySelector('legend')?.textContent).toContain('Attendee 1');
    expect(attendeeCards()[0].querySelector('legend')?.textContent).not.toContain('(you)');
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
    expect(card.querySelector('#gender-0')).not.toBeNull();
    expect(card.querySelector('#nationality-0')).not.toBeNull();
    expect(card.querySelector('input[formControlName="dateOfBirth"]')).toBeNull();
    expect(card.querySelector('input[formControlName="idNumber"]')).toBeNull();
  });

  // The test above proves the extra fields are *drawn* for the event's own selection. These
  // two prove they are also *required*, which is a different question and was the bug: the
  // form used to be built in a field initialiser, before the input was bound, so attendee 1
  // rendered the field with no validator on it while attendee 2 was correct. Asserting on
  // attendee 2 as well is what makes the pair meaningful - a fix that broke both equally
  // would still pass either one alone.
  it('will not submit attendee 1 with a required field left empty', async () => {
    fixture.componentRef.setInput('requiredAttendeeFields', ['FirstName', 'Surname', 'DateOfBirth']);
    await fixture.whenStable();

    buttonNamed('Register')!.click();
    await fixture.whenStable();

    fillName(attendeeCards()[0], 'Pat', 'Participant');
    await fixture.whenStable();

    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http.expectNone(REGISTER_URL);
  });

  it('will not submit a later attendee with a required field left empty', async () => {
    fixture.componentRef.setInput('requiredAttendeeFields', ['FirstName', 'Surname', 'DateOfBirth']);
    await fixture.whenStable();

    buttonNamed('Register')!.click();
    await fixture.whenStable();

    fillName(attendeeCards()[0], 'Pat', 'Participant');
    fillDateOfBirth(attendeeCards()[0], '1995-04-01');
    await fixture.whenStable();

    buttonNamed('Add another person')!.click();
    await fixture.whenStable();

    // Attendee 2's name is filled but their birth date is not.
    fillName(attendeeCards()[1], 'Friend', 'One');
    await fixture.whenStable();

    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http.expectNone(REGISTER_URL);
  });

  it('submits once every attendee has the fields this event collects', async () => {
    fixture.componentRef.setInput('requiredAttendeeFields', ['FirstName', 'Surname', 'DateOfBirth']);
    await fixture.whenStable();

    buttonNamed('Register')!.click();
    await fixture.whenStable();

    fillName(attendeeCards()[0], 'Pat', 'Participant');
    fillDateOfBirth(attendeeCards()[0], '1995-04-01');
    await fixture.whenStable();

    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    const request = http.expectOne(REGISTER_URL);
    expect(request.request.body.attendees[0].dateOfBirth).toBe('1995-04-01');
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

  it('offers the waitlist only for the FULLY_BOOKED code, not just any refusal', async () => {
    await openFormAndFillFirstAttendee();
    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http
      .expectOne(REGISTER_URL)
      .flush(
        {
          detail: 'The party would pass the ten-ticket cap for this participant at this event.',
          errorCode: 'PERSONAL_CAP_EXCEEDED',
        },
        { status: 409, statusText: 'Conflict' },
      );
    await fixture.whenStable();

    expect(buttonNamed('Join waitlist instead')).toBeUndefined();
  });

  // #186: this used to string-match the message byte for byte, so rewording it would have
  // silently dropped the offer. These two prove the decision now rides on the code alone.
  it('does not offer the waitlist for the old message text with no code attached', async () => {
    await openFormAndFillFirstAttendee();
    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http
      .expectOne(REGISTER_URL)
      .flush({ detail: 'This event is fully booked.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(buttonNamed('Join waitlist instead')).toBeUndefined();
  });

  it('offers the waitlist for the code even if the message has been reworded', async () => {
    await openFormAndFillFirstAttendee();
    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http.expectOne(REGISTER_URL).flush(
      { detail: 'Sorry, no seats are left for this event.', errorCode: 'FULLY_BOOKED' },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(buttonNamed('Join waitlist instead')).toBeDefined();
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

  it('checking "I\'m registering for myself" fills the first card from the profile', async () => {
    fixture.componentRef.setInput('requiredAttendeeFields', [
      'FirstName',
      'Surname',
      'DateOfBirth',
      'Gender',
      'Nationality',
      'IdNumber',
    ]);
    await fixture.whenStable();

    buttonNamed('Register')!.click();
    await fixture.whenStable();

    const card = attendeeCards()[0];
    const checkbox = card.querySelector<HTMLInputElement>('.register-button__myself-check')!;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    http.expectOne(ME_URL).flush(PROFILE);
    await fixture.whenStable();

    expect(card.querySelector<HTMLInputElement>('input[formControlName="firstName"]')!.value).toBe(
      'Pat',
    );
    expect(card.querySelector<HTMLInputElement>('input[formControlName="surname"]')!.value).toBe(
      'Participant',
    );
    expect(card.querySelector<HTMLInputElement>('input[formControlName="dateOfBirth"]')!.value).toBe(
      '1995-06-01',
    );
    expect(card.querySelector('#gender-0')!.textContent).toContain('Prefer not to say');
    expect(card.querySelector('#nationality-0')!.textContent).toContain('Türkiye');
    expect(card.querySelector<HTMLInputElement>('input[formControlName="idNumber"]')!.value).toBe('');
  });

  it('offers "I\'m registering for myself" on a later card when the first is somebody else', async () => {
    buttonNamed('Register')!.click();
    await fixture.whenStable();
    buttonNamed('Add another person')!.click();
    await fixture.whenStable();

    expect(attendeeCards()[0].querySelector('.register-button__myself-check')).not.toBeNull();
    expect(attendeeCards()[1].querySelector('.register-button__myself-check')).not.toBeNull();
  });

  it('hides the myself checkbox on the other cards once it is used', async () => {
    buttonNamed('Register')!.click();
    await fixture.whenStable();
    buttonNamed('Add another person')!.click();
    await fixture.whenStable();

    const first = attendeeCards()[0].querySelector<HTMLInputElement>('.register-button__myself-check')!;
    first.checked = true;
    first.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    http.expectOne(ME_URL).flush(PROFILE);
    await fixture.whenStable();

    expect(attendeeCards()[1].querySelector('.register-button__myself-check')).toBeNull();
  });

  it('does not offer the myself checkbox again when they already hold a ticket in their own name', async () => {
    const store: Record<string, string> = {};
    vi.stubGlobal('localStorage', {
      getItem: (key: string) => store[key] ?? null,
      setItem: (key: string, value: string) => {
        store[key] = value;
      },
      removeItem: (key: string) => {
        delete store[key];
      },
    });

    const payload = {
      sub: 'user-1',
      name: 'Pat Participant',
      email: 'pat@eventticket.local',
      role: 'Participant',
      exp: Math.floor(Date.now() / 1000) + 3600,
    };
    TestBed.inject(AuthService).setAccessToken(
      'header.' + btoa(JSON.stringify(payload)) + '.signature',
    );

    buttonNamed('Register')!.click();
    await fixture.whenStable();
    http.expectOne(MINE_URL).flush([
      {
        id: TICKET_ID,
        eventId: EVENT_ID,
        eventTitle: 'Summit',
        eventStartDate: '2026-10-01',
        ticketNumber: 'EVT-1',
        attendeeName: 'Pat Participant',
        status: 'Active',
        createdDate: '2026-09-01',
      },
    ]);
    await fixture.whenStable();

    expect(attendeeCards()[0].querySelector('.register-button__myself-check')).toBeNull();
  });

  it('shows that the same attendee cannot be registered twice', async () => {
    await openFormAndFillFirstAttendee();
    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    http.expectOne(REGISTER_URL).flush(
      {
        detail: 'You already hold a ticket for this event with these attendee details.',
        errorCode: 'DUPLICATE_ATTENDEE',
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(errorText()).toContain('The same person cannot be registered twice');
  });

  it('does not prefill a field this event did not ask for', async () => {
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);

    // Names only — the default. The profile still holds a gender and a nationality.
    buttonNamed('Register')!.click();
    await fixture.whenStable();

    const card = attendeeCards()[0];
    const checkbox = card.querySelector<HTMLInputElement>('.register-button__myself-check')!;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    http.expectOne(ME_URL).flush(PROFILE);
    await fixture.whenStable();

    expect(card.querySelector('#gender-0')).toBeNull();
    expect(card.querySelector('#nationality-0')).toBeNull();

    buttonNamed('Confirm registration')!.click();
    await fixture.whenStable();

    const request = http.expectOne(REGISTER_URL);
    expect(request.request.body.attendees[0]).toEqual({
      firstName: 'Pat',
      surname: 'Participant',
      dateOfBirth: null,
      gender: null,
      nationality: null,
      idNumber: null,
    });
  });

  it('unchecking the box clears the first card again', async () => {
    buttonNamed('Register')!.click();
    await fixture.whenStable();

    const card = attendeeCards()[0];
    const checkbox = card.querySelector<HTMLInputElement>('.register-button__myself-check')!;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    http.expectOne(ME_URL).flush(PROFILE);
    await fixture.whenStable();

    checkbox.checked = false;
    checkbox.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(card.querySelector<HTMLInputElement>('input[formControlName="firstName"]')!.value).toBe(
      '',
    );
    expect(card.querySelector<HTMLInputElement>('input[formControlName="surname"]')!.value).toBe('');
  });

  it('a failed profile load leaves the card empty and says so', async () => {
    buttonNamed('Register')!.click();
    await fixture.whenStable();

    const card = attendeeCards()[0];
    const checkbox = card.querySelector<HTMLInputElement>('.register-button__myself-check')!;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    http.expectOne(ME_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(card.querySelector<HTMLInputElement>('input[formControlName="firstName"]')!.value).toBe(
      '',
    );
    expect(errorText()).toContain('Could not load your profile');
    expect(checkbox.checked).toBe(false);
  });

  it('the gender listbox opens under the trigger with the same options the profile uses', async () => {
    fixture.componentRef.setInput('requiredAttendeeFields', ['FirstName', 'Surname', 'Gender']);
    await fixture.whenStable();

    buttonNamed('Register')!.click();
    await fixture.whenStable();

    const card = attendeeCards()[0];
    expect(card.querySelector('#gender-list-0')).toBeNull();

    card.querySelector<HTMLButtonElement>('#gender-0')!.click();
    await fixture.whenStable();

    const list = card.querySelector('#gender-list-0');
    expect(list).not.toBeNull();
    expect(list!.textContent).toContain('Female');
    expect(list!.textContent).toContain('Male');
    expect(list!.textContent).toContain('Prefer not to say');

    const female = Array.from(list!.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('Female'),
    )!;
    female.click();
    await fixture.whenStable();

    expect(card.querySelector('#gender-list-0')).toBeNull();
    expect(card.querySelector('#gender-0')!.textContent).toContain('Female');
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

describe('splitProfileName', () => {
  it('splits on the first space and keeps the rest as the surname', () => {
    expect(splitProfileName('Pat Participant')).toEqual({
      firstName: 'Pat',
      surname: 'Participant',
    });
    expect(splitProfileName('  Mary Ann Smith  ')).toEqual({
      firstName: 'Mary',
      surname: 'Ann Smith',
    });
  });

  it('leaves surname empty when there is no space, rather than inventing one', () => {
    expect(splitProfileName('Madonna')).toEqual({ firstName: 'Madonna', surname: '' });
  });
});

describe('profileDateInputValue', () => {
  it('keeps a calendar date and trims a longer ISO timestamp', () => {
    expect(profileDateInputValue('1995-06-01')).toBe('1995-06-01');
    expect(profileDateInputValue('1995-06-01T00:00:00Z')).toBe('1995-06-01');
    expect(profileDateInputValue(null)).toBe('');
  });
});
