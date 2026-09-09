import { HttpContext, HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

const PUBLIC_AUTH_PATHS = ['/api/auth/register', '/api/auth/login', '/api/auth/refresh'];

/** Marks a request as "already retried once" so a 401 after a refresh does not loop forever. */
const RETRIED_AFTER_REFRESH = new HttpContextToken<boolean>(() => false);

/**
 * On a 401 from our own API - and only once per request - refreshes the access token and
 * replays the original request. Signs out and sends the user to sign-in if the refresh
 * itself fails.
 *
 * <b>Only for a request that actually carried a session.</b> A 401 on a request sent without
 * one is not an expired session; it is an anonymous caller reaching an endpoint that needs an
 * account, which is an ordinary answer and the caller's own to handle. Treating the two alike
 * is what made every public page bounce to sign-in (#160): the shell fetches the venue list on
 * every page load, that one request 401s for a signed-out visitor, and the redirect below threw
 * away a page whose own data had loaded perfectly well.
 */
export const refreshOnUnauthorizedInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  return next(request).pipe(
    catchError((error: unknown) => {
      const isPublicAuthPath = PUBLIC_AUTH_PATHS.some((path) => request.url.includes(path));
      const alreadyRetried = request.context.get(RETRIED_AFTER_REFRESH);

      // Read off the request rather than from AuthService: this asks what was true when the
      // request went out, and a sign-out on another tab between send and answer would make the
      // service say something different from what actually happened. `authInterceptor` runs
      // ahead of this one and sets the header only when there is a token.
      const carriedNoSession = !request.headers.has('Authorization');

      if (
        !(error instanceof HttpErrorResponse) ||
        error.status !== 401 ||
        isPublicAuthPath ||
        alreadyRetried ||
        carriedNoSession
      ) {
        return throwError(() => error);
      }

      return auth.refreshAccessToken().pipe(
        switchMap((refreshed) => {
          if (!refreshed) {
            auth.signOut();
            router.navigate(['/sign-in']);
            return throwError(() => error);
          }

          const retried = request.clone({
            setHeaders: { Authorization: `Bearer ${auth.accessToken()}` },
            context: request.context.set(RETRIED_AFTER_REFRESH, true),
          });
          return next(retried);
        }),
      );
    }),
  );
};
