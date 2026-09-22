import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, map, of, shareReplay, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AuthResult,
  ChangePasswordRequest,
  CurrentUserProfile,
  ForgotPasswordRequest,
  LoginRequest,
  RegisterOrganizerRequest,
  RegisterRequest,
  ResetPasswordRequest,
  UpdateProfileRequest,
} from './auth.models';
import { CurrentUser, UserRole } from './user-role';

const ACCESS_TOKEN_KEY = 'eventticket.access-token';
const REFRESH_TOKEN_KEY = 'eventticket.refresh-token';

/**
 * Holds the tokens and the identity the access token carries.
 *
 * The claims are read only to decide what to show. Every real permission decision is made
 * again on the server, which is the only place a forged token would be caught.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  private readonly token = signal<string | null>(readStored(ACCESS_TOKEN_KEY));
  private readonly refreshTokenValue = signal<string | null>(readStored(REFRESH_TOKEN_KEY));

  readonly accessToken = this.token.asReadonly();

  readonly currentUser = computed<CurrentUser | null>(() => {
    const token = this.token();
    return token ? readClaims(token) : null;
  });

  readonly isSignedIn = computed(() => this.currentUser() !== null);

  readonly role = computed<UserRole | null>(() => this.currentUser()?.role ?? null);

  /** Shares one in-flight refresh call across every request that races into a 401 at once. */
  private refreshInFlight$: Observable<boolean> | null = null;

  register(request: RegisterRequest): Observable<void> {
    return this.http
      .post<AuthResult>(`${environment.apiBaseUrl}/api/auth/register`, request)
      .pipe(tap((result) => this.applyAuthResult(result)), map(() => undefined));
  }

  registerOrganizer(request: RegisterOrganizerRequest): Observable<void> {
    return this.http
      .post<AuthResult>(`${environment.apiBaseUrl}/api/auth/register-organizer`, request)
      .pipe(tap((result) => this.applyAuthResult(result)), map(() => undefined));
  }

  signIn(request: LoginRequest): Observable<void> {
    return this.http
      .post<AuthResult>(`${environment.apiBaseUrl}/api/auth/login`, request)
      .pipe(tap((result) => this.applyAuthResult(result)), map(() => undefined));
  }

  /**
   * Clears the local session immediately - sign-out must not wait on the network - and
   * revokes the refresh token on the server on a best-effort basis. A failed revocation is
   * not surfaced: the token is still gone from this browser, which is what signing out means
   * from the user's side.
   */
  signOut(): void {
    const refreshToken = this.refreshTokenValue();
    this.setAccessToken(null);
    this.refreshTokenValue.set(null);
    clearStored(REFRESH_TOKEN_KEY);

    if (refreshToken) {
      this.http
        .post(`${environment.apiBaseUrl}/api/auth/logout`, { refreshToken })
        .pipe(catchError(() => of(null)))
        .subscribe();
    }
  }

  getCurrentUser(): Observable<CurrentUserProfile> {
    return this.http.get<CurrentUserProfile>(`${environment.apiBaseUrl}/api/auth/me`);
  }

  updateProfile(request: UpdateProfileRequest): Observable<CurrentUserProfile> {
    return this.http.put<CurrentUserProfile>(`${environment.apiBaseUrl}/api/auth/me`, request);
  }

  changePassword(request: ChangePasswordRequest): Observable<void> {
    return this.http
      .post<void>(`${environment.apiBaseUrl}/api/auth/me/password`, request)
      .pipe(map(() => undefined));
  }

  /**
   * Always resolves - the API answers 204 whether or not the address is registered, by
   * design, so there is nothing case-specific for a caller here to branch on.
   */
  forgotPassword(request: ForgotPasswordRequest): Observable<void> {
    return this.http
      .post<void>(`${environment.apiBaseUrl}/api/auth/forgot-password`, request)
      .pipe(map(() => undefined));
  }

  resetPassword(request: ResetPasswordRequest): Observable<void> {
    return this.http
      .post<void>(`${environment.apiBaseUrl}/api/auth/reset-password`, request)
      .pipe(map(() => undefined));
  }

  /** Used by the interceptor on a 401. Deduplicated so concurrent 401s share one HTTP call. */
  refreshAccessToken(): Observable<boolean> {
    if (this.refreshInFlight$) {
      return this.refreshInFlight$;
    }

    const refreshToken = this.refreshTokenValue();
    if (!refreshToken) {
      return of(false);
    }

    this.refreshInFlight$ = this.http
      .post<AuthResult>(`${environment.apiBaseUrl}/api/auth/refresh`, { refreshToken })
      .pipe(
        tap((result) => this.applyAuthResult(result)),
        map(() => true),
        catchError(() => {
          this.setAccessToken(null);
          this.refreshTokenValue.set(null);
          clearStored(REFRESH_TOKEN_KEY);
          return of(false);
        }),
        // Once this settles, forget it - the *next* 401 starts a fresh refresh.
        finalize(() => (this.refreshInFlight$ = null)),
        shareReplay(1),
      );

    return this.refreshInFlight$;
  }

  hasAnyRole(...roles: readonly UserRole[]): boolean {
    const role = this.role();
    return role !== null && roles.includes(role);
  }

  /**
   * Public so a test can sign in as a given role without a real token: see
   * app.routes.spec.ts. The claims are read without verifying the signature - that is the
   * API's job - so this is only ever a rendering shortcut, never a security boundary.
   */
  setAccessToken(token: string | null): void {
    if (token) {
      localStorage.setItem(ACCESS_TOKEN_KEY, token);
    } else {
      clearStored(ACCESS_TOKEN_KEY);
    }
    this.token.set(token);
  }

  private applyAuthResult(result: AuthResult): void {
    this.setAccessToken(result.accessToken);
    localStorage.setItem(REFRESH_TOKEN_KEY, result.refreshToken);
    this.refreshTokenValue.set(result.refreshToken);
  }
}

function readStored(key: string): string | null {
  // Guards against a browser with storage blocked, where touching localStorage throws.
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

function clearStored(key: string): void {
  try {
    localStorage.removeItem(key);
  } catch {
    // Same guard as readStored: nothing to clean up if storage was never reachable.
  }
}

/**
 * `atob` decodes base64 into a byte string one code unit per byte, so a name like "Özlem"
 * comes back mangled the moment `JSON.parse` reads those bytes as UTF-16 instead of UTF-8.
 * Decoding through a byte array and `TextDecoder` reads the same bytes as UTF-8, which is
 * what the API actually encoded the claim as. See PR #12 review; tracked as issue #16.
 */
function decodeBase64Url(segment: string): string {
  const base64 = segment.replace(/-/g, '+').replace(/_/g, '/');
  const bytes = Uint8Array.from(atob(base64), (char) => char.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}

/**
 * Reads the payload of a JWT without verifying it. Verification is the job of the API; all
 * this decides is which menu items to draw.
 */
function readClaims(token: string): CurrentUser | null {
  const payload = token.split('.')[1];
  if (!payload) {
    return null;
  }

  try {
    const json = decodeBase64Url(payload);
    const claims = JSON.parse(json) as Record<string, string | number>;

    const expiresAt = Number(claims['exp']);
    if (Number.isFinite(expiresAt) && expiresAt * 1000 <= Date.now()) {
      return null;
    }

    return {
      id: String(claims['sub'] ?? ''),
      name: String(claims['name'] ?? ''),
      email: String(claims['email'] ?? ''),
      role: claims['role'] as UserRole,
      isApproved: claims['isApproved'] !== 'false',
    };
  } catch {
    return null;
  }
}
