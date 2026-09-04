import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../environments/environment';
import { ResetPasswordPage } from './reset-password-page';

const RESET_PASSWORD_URL = `${environment.apiBaseUrl}/api/auth/reset-password`;

describe('ResetPasswordPage', () => {
  let fixture: ComponentFixture<ResetPasswordPage>;
  let http: HttpTestingController;

  const newPasswordInput = (): HTMLInputElement =>
    fixture.nativeElement.querySelector('input[formControlName="newPassword"]');
  const confirmPasswordInput = (): HTMLInputElement =>
    fixture.nativeElement.querySelector('input[formControlName="confirmPassword"]');
  const submitButton = (): HTMLButtonElement | null =>
    fixture.nativeElement.querySelector('button[type="submit"]');
  const text = (): string => fixture.nativeElement.textContent ?? '';

  async function createWith(queryParams: Record<string, string> = {}): Promise<void> {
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
    fixture = TestBed.createComponent(ResetPasswordPage);
    await fixture.whenStable();
  }

  function fillAndSubmit(newPassword: string, confirmPassword: string): void {
    newPasswordInput().value = newPassword;
    newPasswordInput().dispatchEvent(new Event('input'));
    confirmPasswordInput().value = confirmPassword;
    confirmPasswordInput().dispatchEvent(new Event('input'));
    submitButton()!.click();
  }

  it('has nothing to reset without a token, and offers a new link instead of a form', async () => {
    await createWith();

    expect(text()).toContain('missing its reset token');
    expect(submitButton()).toBeNull();
    http.expectNone(RESET_PASSWORD_URL);
  });

  it('spends the token from the query param and shows success', async () => {
    await createWith({ token: 'a-real-token' });

    fillAndSubmit('NewPassw0rd', 'NewPassw0rd');
    await fixture.whenStable();

    const request = http.expectOne(RESET_PASSWORD_URL);
    expect(request.request.body).toEqual({ token: 'a-real-token', newPassword: 'NewPassw0rd' });
    request.flush(null);
    await fixture.whenStable();

    expect(text()).toContain('Your password has been reset');
  });

  it('refuses to submit when the passwords do not match', async () => {
    await createWith({ token: 'a-real-token' });

    fillAndSubmit('NewPassw0rd', 'Different1');
    await fixture.whenStable();

    expect(text()).toContain('do not match');
    http.expectNone(RESET_PASSWORD_URL);
  });

  it('shows an invalid-link message and a way to request a new one on a 401', async () => {
    await createWith({ token: 'stale-token' });

    fillAndSubmit('NewPassw0rd', 'NewPassw0rd');
    await fixture.whenStable();

    http.expectOne(RESET_PASSWORD_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();

    expect(text()).toContain('invalid or has expired');
    expect(text()).toContain('Request a new link');
  });

  it('falls back to a generic message for anything else', async () => {
    await createWith({ token: 'a-real-token' });

    fillAndSubmit('NewPassw0rd', 'NewPassw0rd');
    await fixture.whenStable();

    http.expectOne(RESET_PASSWORD_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(text()).toContain('Something went wrong');
  });
});
