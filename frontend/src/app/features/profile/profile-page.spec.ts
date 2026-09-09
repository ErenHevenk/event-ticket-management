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
