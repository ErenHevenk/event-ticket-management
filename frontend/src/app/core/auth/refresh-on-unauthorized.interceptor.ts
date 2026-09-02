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
 */
export const refreshOnUnauthorizedInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  return next(request).pipe(
    catchError((error: unknown) => {
      const isPublicAuthPath = PUBLIC_AUTH_PATHS.some((path) => request.url.includes(path));
      const alreadyRetried = request.context.get(RETRIED_AFTER_REFRESH);

      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || isPublicAuthPath || alreadyRetried) {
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
