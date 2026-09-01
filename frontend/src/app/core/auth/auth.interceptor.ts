import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

/**
 * Attaches the access token to requests aimed at our own API.
 *
 * The origin check matters: without it, every third-party request the application ever
 * makes would carry our bearer token to somebody else.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const token = inject(AuthService).accessToken();

  if (!token || !isOurApi(request.url)) {
    return next(request);
  }

  return next(
    request.clone({
      setHeaders: { Authorization: `Bearer ${token}` },
    }),
  );
};

function isOurApi(url: string): boolean {
  // A relative URL is same-origin, which in production is where the API lives.
  if (url.startsWith('/')) {
    return true;
  }

  return environment.apiBaseUrl.length > 0 && url.startsWith(environment.apiBaseUrl);
}
