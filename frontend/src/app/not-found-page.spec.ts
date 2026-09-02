import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';
import { AuthService } from './core/auth/auth.service';
import { NotFoundPage } from './not-found-page';

describe('NotFoundPage', () => {
  let fixture: ComponentFixture<NotFoundPage>;

  const link = (): HTMLAnchorElement => fixture.nativeElement.querySelector('a.button');

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
  });

  it('points an anonymous visitor at sign-in', async () => {
    fixture = TestBed.createComponent(NotFoundPage);
    await fixture.whenStable();

    expect(link().textContent?.trim()).toBe('Go to sign-in');
    expect(link().getAttribute('href')).toBe('/sign-in');
  });

  it('points a signed-in visitor back at events instead', async () => {
    TestBed.inject(AuthService).setAccessToken(fakeToken());

    fixture = TestBed.createComponent(NotFoundPage);
    await fixture.whenStable();

    expect(link().textContent?.trim()).toBe('Back to events');
    expect(link().getAttribute('href')).toBe('/events');
  });
});

function fakeToken(): string {
  const payload = {
    sub: 'user-1',
    name: 'Pat Participant',
    email: 'pat@eventticket.local',
    role: 'Participant',
    exp: Math.floor(Date.now() / 1000) + 3600,
  };

  const encode = (value: object) =>
    btoa(JSON.stringify(value)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode(payload)}.signature`;
}
