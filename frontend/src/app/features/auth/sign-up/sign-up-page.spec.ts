import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../../environments/environment';
import { SignUpPage } from './sign-up-page';

const REGISTER_URL = `${environment.apiBaseUrl}/api/auth/register`;

describe('SignUpPage', () => {
  let fixture: ComponentFixture<SignUpPage>;
  let http: HttpTestingController;

  const nameInput = (): HTMLInputElement => fixture.nativeElement.querySelector('input[formControlName="name"]');
  const emailInput = (): HTMLInputElement => fixture.nativeElement.querySelector('input[type="email"]');
  const passwordInput = (): HTMLInputElement =>
    fixture.nativeElement.querySelector('input[formControlName="password"]');
  const confirmInput = (): HTMLInputElement =>
    fixture.nativeElement.querySelector('input[formControlName="confirmPassword"]');
  const submitButton = (): HTMLButtonElement => fixture.nativeElement.querySelector('button[type="submit"]');
  const toggleButtons = (): HTMLButtonElement[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.password-toggle'));
  const fieldErrors = (): string =>
    Array.from(fixture.nativeElement.querySelectorAll('.field-error') as NodeListOf<HTMLElement>)
      .map((el) => el.textContent)
      .join(' ');
  const errorText = (): string | null =>
    fixture.nativeElement.querySelector('.form-error')?.textContent ?? null;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SignUpPage);
  });

  function fill(name: string, email: string, password: string, confirmPassword: string): void {
    nameInput().value = name;
    nameInput().dispatchEvent(new Event('input'));
    emailInput().value = email;
    emailInput().dispatchEvent(new Event('input'));
    passwordInput().value = password;
    passwordInput().dispatchEvent(new Event('input'));
    confirmInput().value = confirmPassword;
    confirmInput().dispatchEvent(new Event('input'));
  }

  it('rejects a weak password the same way the backend validator would', () => {
    fixture.detectChanges();
    fill('Pat Participant', 'pat@eventticket.local', 'alllowercase1', 'alllowercase1');
    submitButton().click();
    fixture.detectChanges();

    expect(fieldErrors()).toContain('uppercase letter');
    http.expectNone(REGISTER_URL);
  });

  it('rejects a confirmation that does not match the password', () => {
    fixture.detectChanges();
    fill('Pat Participant', 'pat@eventticket.local', 'Str0ngPass!', 'Different1!');
    submitButton().click();
    fixture.detectChanges();

    expect(fieldErrors()).toContain('Passwords do not match.');
    http.expectNone(REGISTER_URL);
  });

  it('toggles the password and the confirmation fields independently', () => {
    fixture.detectChanges();
    const [passwordToggle, confirmToggle] = toggleButtons();

    passwordToggle.click();
    fixture.detectChanges();

    expect(passwordInput().type).toBe('text');
    expect(confirmInput().type).toBe('password');

    confirmToggle.click();
    fixture.detectChanges();

    expect(confirmInput().type).toBe('text');
  });

  it('registers and lands on the profile page', async () => {
    const router = TestBed.inject(Router);
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    fixture.detectChanges();
    fill('Pat Participant', 'pat@eventticket.local', 'Str0ngPass!', 'Str0ngPass!');
    submitButton().click();
    fixture.detectChanges();

    const request = http.expectOne(REGISTER_URL);
    expect(request.request.body).toEqual({
      name: 'Pat Participant',
      email: 'pat@eventticket.local',
      password: 'Str0ngPass!',
    });
    request.flush({
      accessToken: 'access-token',
      accessTokenExpiresAt: '2026-09-02T13:00:00Z',
      refreshToken: 'refresh-token',
      refreshTokenExpiresAt: '2026-09-09T12:00:00Z',
    });
    await fixture.whenStable();

    expect(navigateByUrl).toHaveBeenCalledWith('/profile');
  });

  it('shows a duplicate-account error on a 409', async () => {
    fixture.detectChanges();
    fill('Pat Participant', 'pat@eventticket.local', 'Str0ngPass!', 'Str0ngPass!');
    submitButton().click();
    fixture.detectChanges();

    http.expectOne(REGISTER_URL).flush(null, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(errorText()).toContain('An account with this email already exists.');
  });

  /** ADR-0312's AuthRegister policy - the two endpoints most likely to actually trip it. */
  it('shows a rate-limited message on a 429, not the generic failure', async () => {
    fixture.detectChanges();
    fill('Pat Participant', 'pat@eventticket.local', 'Str0ngPass!', 'Str0ngPass!');
    submitButton().click();
    fixture.detectChanges();

    http.expectOne(REGISTER_URL).flush('Too Many Requests', { status: 429, statusText: 'Too Many Requests' });
    await fixture.whenStable();

    expect(errorText()).toContain('Too many attempts. Please wait a few minutes and try again.');
    expect(errorText()).not.toContain('Something went wrong');
  });
});
