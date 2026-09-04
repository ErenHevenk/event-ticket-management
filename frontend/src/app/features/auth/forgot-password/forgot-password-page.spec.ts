import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { ForgotPasswordPage } from './forgot-password-page';

const FORGOT_PASSWORD_URL = `${environment.apiBaseUrl}/api/auth/forgot-password`;

describe('ForgotPasswordPage', () => {
  let fixture: ComponentFixture<ForgotPasswordPage>;
  let http: HttpTestingController;

  const emailInput = (): HTMLInputElement => fixture.nativeElement.querySelector('input[type="email"]');
  const submitButton = (): HTMLButtonElement => fixture.nativeElement.querySelector('button[type="submit"]');
  const text = (): string => fixture.nativeElement.textContent ?? '';

  function fillAndSubmit(email: string): void {
    emailInput().value = email;
    emailInput().dispatchEvent(new Event('input'));
    submitButton().click();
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
    fixture = TestBed.createComponent(ForgotPasswordPage);
    await fixture.whenStable();
  });

  it('marks the field touched and sends nothing when the form is empty', async () => {
    submitButton().click();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.field-error')).not.toBeNull();
    http.expectNone(FORGOT_PASSWORD_URL);
  });

  it('sends the email and shows the same success message every time', async () => {
    fillAndSubmit('participant@eventticket.local');
    await fixture.whenStable();

    const request = http.expectOne(FORGOT_PASSWORD_URL);
    expect(request.request.body).toEqual({ email: 'participant@eventticket.local' });
    request.flush(null);
    await fixture.whenStable();

    expect(text()).toContain('If an account exists for that email');
    // The form is gone - nothing left to resubmit, which is also the tell that this branch
    // does not distinguish a real account from a made-up one.
    expect(emailInput()).toBeNull();
  });

  it('shows a rate-limit message on a 429', async () => {
    fillAndSubmit('participant@eventticket.local');
    await fixture.whenStable();

    http.expectOne(FORGOT_PASSWORD_URL).flush(null, { status: 429, statusText: 'Too Many Requests' });
    await fixture.whenStable();

    expect(text()).toContain('Too many attempts');
  });

  it('falls back to a generic message for anything else', async () => {
    fillAndSubmit('participant@eventticket.local');
    await fixture.whenStable();

    http.expectOne(FORGOT_PASSWORD_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('Something went wrong');
  });
});
