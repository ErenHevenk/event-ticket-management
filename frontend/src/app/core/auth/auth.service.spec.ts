import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  it('reads a non-ASCII name claim correctly instead of mangling it', () => {
    // `atob` alone decodes base64 one code unit per byte, so a UTF-8-encoded "Özlem" comes
    // back as garbage; decoding through TextDecoder reads the same bytes as UTF-8. See PR #12
    // review, tracked as issue #16.
    service.setAccessToken(fakeToken({ name: 'Özlem Öğretmen', email: 'ozlem@eventticket.local' }));

    expect(service.currentUser()?.name).toBe('Özlem Öğretmen');
  });

  it('treats an expired token as signed out', () => {
    service.setAccessToken(fakeToken({ exp: Math.floor(Date.now() / 1000) - 60 }));

    expect(service.isSignedIn()).toBe(false);
    expect(service.currentUser()).toBeNull();
  });

  it('clears the local session immediately on sign-out, without waiting on the network', () => {
    service.signIn({ email: 'pat@eventticket.local', password: 'Str0ngPass!' }).subscribe();
    http.expectOne(`${environment.apiBaseUrl}/api/auth/login`).flush({
      accessToken: fakeToken({}),
      accessTokenExpiresAt: '2026-09-02T13:00:00Z',
      refreshToken: 'refresh-token',
      refreshTokenExpiresAt: '2026-09-09T12:00:00Z',
    });

    service.signOut();

    expect(service.isSignedIn()).toBe(false);
    expect(localStorage.getItem('eventticket.refresh-token')).toBeNull();

    http.expectOne(`${environment.apiBaseUrl}/api/auth/logout`).flush(null);
  });

  it('does not fail sign-out when there was no refresh token to revoke', () => {
    service.setAccessToken(fakeToken({}));

    expect(() => service.signOut()).not.toThrow();
    http.expectNone(`${environment.apiBaseUrl}/api/auth/logout`);
  });
});

function fakeToken(claims: Record<string, unknown>): string {
  const payload = {
    sub: 'user-1',
    name: 'Pat Participant',
    email: 'pat@eventticket.local',
    role: 'Participant',
    exp: Math.floor(Date.now() / 1000) + 3600,
    ...claims,
  };

  const encode = (value: object) => {
    const bytes = new TextEncoder().encode(JSON.stringify(value));
    const binary = Array.from(bytes, (byte) => String.fromCharCode(byte)).join('');
    return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  };

  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode(payload)}.signature`;
}
