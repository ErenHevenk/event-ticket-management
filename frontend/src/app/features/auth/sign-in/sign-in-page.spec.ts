import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '../../../../environments/environment';
import { SignInPage } from './sign-in-page';

const LOGIN_URL = `${environment.apiBaseUrl}/api/auth/login`;

describe('SignInPage', () => {
  let fixture: ComponentFixture<SignInPage>;
  let http: HttpTestingController;

  const emailInput = (): HTMLInputElement => fixture.nativeElement.querySelector('input[type="email"]');
  const passwordInput = (): HTMLInputElement =>
    fixture.nativeElement.querySelector('input[formControlName="password"]');
  const submitButton = (): HTMLButtonElement => fixture.nativeElement.querySelector('button[type="submit"]');
  const toggleButton = (): HTMLButtonElement => fixture.nativeElement.querySelector('.password-toggle');
  const errorText = (): string | null =>
    fixture.nativeElement.querySelector('.form-error')?.textContent ?? null;

  async function createWith(queryParams: Record<string, string> = {}): Promise<void> {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap(queryParams) } },
        },
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SignInPage);
    await fixture.whenStable();
  }

  function fillAndSubmit(email: string, password: string): void {
    emailInput().value = email;
    emailInput().dispatchEvent(new Event('input'));
    passwordInput().value = password;
    passwordInput().dispatchEvent(new Event('input'));
    submitButton().click();
  }

  beforeEach(() => createWith());

  it('marks the fields touched and sends nothing when the form is empty', async () => {
    submitButton().click();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelectorAll('.field-error').length).toBeGreaterThan(0);
    http.expectNone(LOGIN_URL);
  });

  it('hides the password behind the eye toggle until it is clicked', () => {
    expect(passwordInput().type).toBe('password');

    toggleButton().click();
    fixture.detectChanges();

    expect(passwordInput().type).toBe('text');
  });

  it('signs in and lands on the home route when the route carries no returnUrl', async () => {
    const router = TestBed.inject(Router);
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    fillAndSubmit('participant@eventticket.local', 'Str0ngPass!');
    await fixture.whenStable();

    const request = http.expectOne(LOGIN_URL);
    expect(request.request.body).toEqual({
      email: 'participant@eventticket.local',
      password: 'Str0ngPass!',
    });
    request.flush({
      accessToken: 'access-token',
      accessTokenExpiresAt: '2026-09-02T13:00:00Z',
      refreshToken: 'refresh-token',
      refreshTokenExpiresAt: '2026-09-09T12:00:00Z',
    });
    await fixture.whenStable();

    expect(navigateByUrl).toHaveBeenCalledWith('/');
  });

  it('honours a returnUrl carried on the route', async () => {
    await createWith({ returnUrl: '/organizer/events' });
    const router = TestBed.inject(Router);
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    fillAndSubmit('organizer@eventticket.local', 'Str0ngPass!');
    await fixture.whenStable();

    http.expectOne(LOGIN_URL).flush({
      accessToken: 'access-token',
      accessTokenExpiresAt: '2026-09-02T13:00:00Z',
      refreshToken: 'refresh-token',
      refreshTokenExpiresAt: '2026-09-09T12:00:00Z',
    });
    await fixture.whenStable();

    expect(navigateByUrl).toHaveBeenCalledWith('/organizer/events');
  });

  it('shows a plain-English credentials error on a 401 and leaves the form usable', async () => {
    fillAndSubmit('participant@eventticket.local', 'wrong-password');
    await fixture.whenStable();

    http.expectOne(LOGIN_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();

    expect(errorText()).toContain('Incorrect email or password.');
    expect(submitButton().disabled).toBe(false);
  });

  it('clears the password on a 401, so a retry does not start from the rejected one', async () => {
    fillAndSubmit('participant@eventticket.local', 'wrong-password');
    await fixture.whenStable();

    http.expectOne(LOGIN_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();

    expect(passwordInput().value).toBe('');
    expect(emailInput().value).toBe('participant@eventticket.local');
  });

  it('falls back to a generic message for anything other than a 401', async () => {
    fillAndSubmit('participant@eventticket.local', 'Str0ngPass!');
    await fixture.whenStable();

    http.expectOne(LOGIN_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(errorText()).toContain('Something went wrong');
  });

  /** ADR-0312's AuthLogin policy - the two endpoints most likely to actually trip it. */
  it('shows a rate-limited message on a 429, not the generic failure', async () => {
    fillAndSubmit('participant@eventticket.local', 'Str0ngPass!');
    await fixture.whenStable();

    http.expectOne(LOGIN_URL).flush('Too Many Requests', { status: 429, statusText: 'Too Many Requests' });
    await fixture.whenStable();

    expect(errorText()).toContain('Too many attempts. Please wait a few minutes and try again.');
    expect(errorText()).not.toContain('Something went wrong');
  });
});
