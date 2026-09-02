import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { UserRole } from './user-role';

/**
 * Keeps a route out of reach of the wrong role.
 *
 * This is a convenience, not a security boundary: it decides what to render, and the API
 * decides what is allowed. Anyone can edit a token in their own browser; nobody can make
 * the server accept it.
 */
export function requireRole(...roles: readonly UserRole[]): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);

    if (!auth.isSignedIn()) {
      return router.createUrlTree(['/sign-in']);
    }

    return auth.hasAnyRole(...roles) ? true : router.createUrlTree(['/access-denied']);
  };
}
