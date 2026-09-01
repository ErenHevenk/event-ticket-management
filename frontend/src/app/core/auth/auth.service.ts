import { Injectable, computed, signal } from '@angular/core';
import { CurrentUser, UserRole } from './user-role';

const TOKEN_STORAGE_KEY = 'eventticket.access-token';

/**
 * Holds the access token and the identity it carries.
 *
 * Signing in is not implemented here on purpose: issuing tokens belongs to the
 * authentication feature. This service is the seam every other feature depends on - it
 * stores whatever token it is handed, exposes the claims as signals, and hands the token to
 * the interceptor and to the SignalR connection.
 *
 * The claims are read only to decide what to show. Every real permission decision is made
 * again on the server, which is the only place a forged token would be caught.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly token = signal<string | null>(readStoredToken());

  readonly accessToken = this.token.asReadonly();

  readonly currentUser = computed<CurrentUser | null>(() => {
    const token = this.token();
    return token ? readClaims(token) : null;
  });

  readonly isSignedIn = computed(() => this.currentUser() !== null);

  readonly role = computed<UserRole | null>(() => this.currentUser()?.role ?? null);

  setAccessToken(token: string): void {
    const trimmed = token.trim();
    localStorage.setItem(TOKEN_STORAGE_KEY, trimmed);
    this.token.set(trimmed);
  }

  signOut(): void {
    localStorage.removeItem(TOKEN_STORAGE_KEY);
    this.token.set(null);
  }

  hasAnyRole(...roles: readonly UserRole[]): boolean {
    const role = this.role();
    return role !== null && roles.includes(role);
  }
}

function readStoredToken(): string | null {
  // Guards against a browser with storage blocked, where touching localStorage throws.
  try {
    return localStorage.getItem(TOKEN_STORAGE_KEY);
  } catch {
    return null;
  }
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
    const json = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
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
    };
  } catch {
    return null;
  }
}
