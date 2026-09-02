import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { CurrentUserProfile } from '../../core/auth/auth.models';
import { ProfilePage } from './profile-page';

const ME_URL = `${environment.apiBaseUrl}/api/auth/me`;

const PROFILE: CurrentUserProfile = {
  id: 'user-1',
  name: 'Pat Participant',
  email: 'pat@eventticket.local',
  role: 'Participant',
  createdDate: '2026-01-15T00:00:00Z',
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
    expect(request.request.body).toEqual({ name: 'Pat P. Updated', email: PROFILE.email });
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
});
