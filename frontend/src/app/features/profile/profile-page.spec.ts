import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/auth/auth.service';
import { CurrentUserProfile } from '../../core/auth/auth.models';
import { ProfilePage } from './profile-page';

const ME_URL = `${environment.apiBaseUrl}/api/auth/me`;
const PASSWORD_URL = `${environment.apiBaseUrl}/api/auth/me/password`;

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
  organizationName: null,
  phone: null,
  isApproved: true,
};

describe('ProfilePage', () => {
  let fixture: ComponentFixture<ProfilePage>;
  let http: HttpTestingController;

  const text = (): string => fixture.nativeElement.textContent ?? '';
  const editButton = (): HTMLButtonElement | null =>
    fixture.nativeElement.querySelector('.profile-card > button');
  const nameInput = (): HTMLInputElement => fixture.nativeElement.querySelector('input[formControlName="name"]');
  const emailInput = (): HTMLInputElement =>
    fixture.nativeElement.querySelector('input[formControlName="email"]');
  const saveButton = (): HTMLButtonElement => fixture.nativeElement.querySelector('button[type="submit"]');
  const cancelButton = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('.profile-actions__secondary');

  const passwordCard = (): HTMLElement =>
    fixture.nativeElement.querySelectorAll('.profile-card')[1];
  const changePasswordButton = (): HTMLButtonElement | null =>
    passwordCard().querySelector(':scope > button');
  const currentPasswordInput = (): HTMLInputElement =>
    passwordCard().querySelector('input[formControlName="currentPassword"]')!;
  const newPasswordInput = (): HTMLInputElement =>
    passwordCard().querySelector('input[formControlName="newPassword"]')!;
  const confirmNewPasswordInput = (): HTMLInputElement =>
    passwordCard().querySelector('input[formControlName="confirmNewPassword"]')!;
  const changePasswordSubmitButton = (): HTMLButtonElement =>
    passwordCard().querySelector('button[type="submit"]')!;
  const changePasswordCancelButton = (): HTMLButtonElement =>
    passwordCard().querySelector('.profile-actions__secondary')!;

  function fillPasswordForm(current: string, next: string, confirm: string): void {
    currentPasswordInput().value = current;
    currentPasswordInput().dispatchEvent(new Event('input'));
    newPasswordInput().value = next;
    newPasswordInput().dispatchEvent(new Event('input'));
    confirmNewPasswordInput().value = confirm;
    confirmNewPasswordInput().dispatchEvent(new Event('input'));
  }

  async function createAndLoad(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfilePage);
    await fixture.whenStable();

    http.expectOne(ME_URL).flush(PROFILE);
    await fixture.whenStable();
  }

  it('loads the profile and shows its fields', async () => {
    await createAndLoad();

    expect(text()).toContain('Pat Participant');
    expect(text()).toContain('pat@eventticket.local');
    expect(text()).toContain('Participant');
  });

  it('shows no incomplete-profile note when the profile is complete', async () => {
    await createAndLoad();

    expect(text()).not.toContain('Your profile is incomplete');
  });

  it('flags an incomplete profile', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfilePage);
    await fixture.whenStable();

    http.expectOne(ME_URL).flush({ ...PROFILE, dateOfBirth: null, isProfileComplete: false });
    await fixture.whenStable();

    expect(text()).toContain('Your profile is incomplete');
  });

  it('shows an error note when the profile fails to load', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfilePage);
    await fixture.whenStable();

    http.expectOne(ME_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('Could not load your profile.');
  });

  it('pre-fills the form with the current values when editing starts', async () => {
    await createAndLoad();

    editButton()!.click();
    await fixture.whenStable();

    expect(nameInput().value).toBe(PROFILE.name);
    expect(emailInput().value).toBe(PROFILE.email);
  });

  it('leaves editing without saving when cancelled', async () => {
    await createAndLoad();

    editButton()!.click();
    await fixture.whenStable();
    cancelButton().click();
    await fixture.whenStable();

    expect(editButton()).not.toBeNull();
    http.expectNone((r) => r.method === 'PUT');
  });

  it('saves the change and shows the updated profile', async () => {
    await createAndLoad();

    editButton()!.click();
    await fixture.whenStable();

    nameInput().value = 'Pat P. Updated';
    nameInput().dispatchEvent(new Event('input'));
    saveButton().click();
    await fixture.whenStable();

    const request = http.expectOne(ME_URL);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      name: 'Pat P. Updated',
      email: PROFILE.email,
      dateOfBirth: PROFILE.dateOfBirth,
      gender: PROFILE.gender,
      nationality: PROFILE.nationality,
      // Never prefilled from the masked value, so it round-trips as "leave unchanged".
      nationalIdNumber: null,
    });
    request.flush({ ...PROFILE, name: 'Pat P. Updated' });
    await fixture.whenStable();

    expect(text()).toContain('Pat P. Updated');
    expect(text()).toContain('Profile updated.');
  });

  it('shows a duplicate-email error on a 409 and keeps the form open', async () => {
    await createAndLoad();

    editButton()!.click();
    await fixture.whenStable();
    saveButton().click();
    await fixture.whenStable();

    http.expectOne(ME_URL).flush(null, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(text()).toContain('An account with this email already exists.');
    expect(saveButton()).not.toBeNull();
  });

  // --- what a refused save says (#158) -----------------------------------------------
  //
  // The server explains itself and the screen used to throw that away. It still does not print
  // the server's own words - FluentValidation is pinned to the invariant culture (ADR-0012), so
  // they are English on a screen translated six ways - it maps the field and the code instead.

  /** Scoped to the control's own label: a bare `.field-error` query would find any of six. */
  const fieldErrorFor = (controlName: string): string | null => {
    const control: HTMLElement | null =
      fixture.nativeElement.querySelector(`[formControlName="${controlName}"]`);

    return control?.closest('label')?.querySelector('.field-error')?.textContent?.trim() ?? null;
  };

  async function saveAndFlush(body: Record<string, unknown>, status = 400): Promise<void> {
    await createAndLoad();

    editButton()!.click();
    await fixture.whenStable();
    saveButton().click();
    await fixture.whenStable();

    http.expectOne(ME_URL).flush(body, { status, statusText: 'Bad Request' });
    await fixture.whenStable();
  }

  const validationBody = (field: string, message: string, code?: string) => ({
    status: 400,
    title: 'Validation failed',
    errors: { [field]: [message] },
    ...(code ? { errorCodes: { [field]: [code] } } : {}),
  });

  it('puts an implausible date of birth under the date field, with the limits filled in', async () => {
    await saveAndFlush(
      validationBody(
        'DateOfBirth',
        'Date of birth must be 1900 or later, in the past, and at least 13 years ago.',
        'PROFILE_DATE_OF_BIRTH_IMPLAUSIBLE',
      ),
    );

    expect(fieldErrorFor('dateOfBirth')).toBe(
      'Enter a date of birth from 1900 onwards, in the past, and at least 13 years ago.',
    );
  });

  it('never renders the server’s own English message', async () => {
    const englishFromTheValidator =
      'Date of birth must be 1900 or later, in the past, and at least 13 years ago.';

    await saveAndFlush(
      validationBody('DateOfBirth', englishFromTheValidator, 'PROFILE_DATE_OF_BIRTH_IMPLAUSIBLE'),
    );

    // The whole point of the mapping. If this ever passes by accident, check that the message
    // above is still one the validator actually writes - a message no longer sent cannot leak.
    expect(text()).not.toContain(englishFromTheValidator);
  });

  it('puts a badly shaped TC kimlik number under the identity number field', async () => {
    await saveAndFlush(
      // Deliberately not the wording this screen shows: if the two matched, the assertion
      // below would pass just as well on an implementation that printed the server's string.
      validationBody('NationalIdNumber', 'The value must be 11 characters in length.',
        'PROFILE_TURKISH_IDENTITY_NUMBER_FORMAT'),
    );

    expect(fieldErrorFor('nationalIdNumber')).toBe('A TC kimlik number is 11 digits.');
    expect(fieldErrorFor('dateOfBirth')).toBeNull();
  });

  it('asks for a nationality against the nationality field, not the number the caller typed', async () => {
    await saveAndFlush(
      validationBody('Nationality', 'Choose a nationality so the identity number is checked...',
        'PROFILE_NATIONALITY_REQUIRED_FOR_ID_NUMBER'),
    );

    expect(fieldErrorFor('nationality')).toBe(
      'Choose a nationality as well, so this number is checked against the right format.',
    );
    expect(fieldErrorFor('nationalIdNumber')).toBeNull();
  });

  it('falls back per field when the code is one it does not know', async () => {
    // FluentValidation's built-in rules report their own codes; an unmapped one should still
    // point at the right box rather than at nothing.
    await saveAndFlush(validationBody('NationalIdNumber', 'Whatever.', 'SomeValidatorNobodyMapped'));

    expect(fieldErrorFor('nationalIdNumber')).toBe('Check this field.');
  });

  it('falls back to the banner when a 400 carries nothing it recognises', async () => {
    await saveAndFlush({ status: 400, title: 'Bad Request' });

    expect(text()).toContain('Could not save your changes.');
  });

  it('clears the previous refusal when the form is saved again', async () => {
    await saveAndFlush(
      validationBody('DateOfBirth', 'Nope.', 'PROFILE_DATE_OF_BIRTH_IMPLAUSIBLE'),
    );
    expect(fieldErrorFor('dateOfBirth')).not.toBeNull();

    saveButton().click();
    await fixture.whenStable();
    http.expectOne(ME_URL).flush(PROFILE);
    await fixture.whenStable();

    editButton()!.click();
    await fixture.whenStable();

    expect(fieldErrorFor('dateOfBirth')).toBeNull();
  });

  it('changes the password, then signs out and leaves for sign-in saying why', async () => {
    // The server ends every session for the account, this one included (#59). Staying on a
    // screen whose token is already dead is the behaviour this replaced.
    await createAndLoad();

    const auth = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const signOut = vi.spyOn(auth, 'signOut').mockImplementation(() => {});
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    changePasswordButton()!.click();
    await fixture.whenStable();
    fillPasswordForm('OldPassw0rd', 'NewPassw0rd', 'NewPassw0rd');
    changePasswordSubmitButton().click();
    await fixture.whenStable();

    const request = http.expectOne(PASSWORD_URL);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      currentPassword: 'OldPassw0rd',
      newPassword: 'NewPassw0rd',
    });
    request.flush(null);
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledWith(['/sign-in'], {
      queryParams: { signedOut: 'password' },
    });
  });

  it('stays put and says why when the current password was wrong', async () => {
    // The control for the test above: a refused change must not sign anybody out.
    await createAndLoad();

    const auth = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const signOut = vi.spyOn(auth, 'signOut').mockImplementation(() => {});
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    changePasswordButton()!.click();
    await fixture.whenStable();
    fillPasswordForm('WrongPassword1', 'NewPassw0rd', 'NewPassw0rd');
    changePasswordSubmitButton().click();
    await fixture.whenStable();

    http.expectOne(PASSWORD_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();

    expect(signOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect(text()).toContain('The current password is incorrect.');
  });

  it('rejects a new password that does not match the confirmation', async () => {
    await createAndLoad();

    changePasswordButton()!.click();
    await fixture.whenStable();
    fillPasswordForm('OldPassw0rd', 'NewPassw0rd', 'Different1');
    changePasswordSubmitButton().click();
    await fixture.whenStable();

    expect(text()).toContain('Passwords do not match.');
    http.expectNone(PASSWORD_URL);
  });

  it('shows a wrong-current-password error on a 401 and keeps the form open', async () => {
    await createAndLoad();

    changePasswordButton()!.click();
    await fixture.whenStable();
    fillPasswordForm('WrongPassword1', 'NewPassw0rd', 'NewPassw0rd');
    changePasswordSubmitButton().click();
    await fixture.whenStable();

    http.expectOne(PASSWORD_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();

    expect(text()).toContain('The current password is incorrect.');
    expect(changePasswordSubmitButton()).not.toBeNull();
  });

  it('clears the current password on a 401, so a retry does not start from the rejected one', async () => {
    await createAndLoad();

    changePasswordButton()!.click();
    await fixture.whenStable();
    fillPasswordForm('WrongPassword1', 'NewPassw0rd', 'NewPassw0rd');
    changePasswordSubmitButton().click();
    await fixture.whenStable();

    http.expectOne(PASSWORD_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();

    expect(currentPasswordInput().value).toBe('');
    expect(newPasswordInput().value).toBe('NewPassw0rd');
  });

  it('leaves the password unchanged when cancelled', async () => {
    await createAndLoad();

    changePasswordButton()!.click();
    await fixture.whenStable();
    changePasswordCancelButton().click();
    await fixture.whenStable();

    expect(changePasswordButton()).not.toBeNull();
    http.expectNone(PASSWORD_URL);
  });
});
