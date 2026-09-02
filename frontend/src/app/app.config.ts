import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { authInterceptor } from './core/auth/auth.interceptor';
import { refreshOnUnauthorizedInterceptor } from './core/auth/refresh-on-unauthorized.interceptor';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),

    // withComponentInputBinding lets a route parameter arrive as a component input, so a
    // screen can take its eventId without injecting the router.
    provideRouter(routes, withComponentInputBinding()),

    // Order matters: authInterceptor attaches the token to the outgoing request first;
    // refreshOnUnauthorizedInterceptor then gets the chance to retry it once on a 401.
    provideHttpClient(withInterceptors([authInterceptor, refreshOnUnauthorizedInterceptor])),
  ],
};
