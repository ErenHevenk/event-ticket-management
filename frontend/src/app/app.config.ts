import { ApplicationConfig, LOCALE_ID, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { authInterceptor } from './core/auth/auth.interceptor';
import { refreshOnUnauthorizedInterceptor } from './core/auth/refresh-on-unauthorized.interceptor';
import { routes } from './app.routes';
import { currentLocaleId } from './core/i18n/locales';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),

    // Dates, numbers and anything else Angular formats follow the reader's language rather
    // than the en-US it compiles with. LOCALE_ID is resolved once for the lifetime of the
    // app, so it takes the stored choice; changing the language afterwards is handled by
    // LocalisedDatePipe, which reads the signal (ADR-0209).
    { provide: LOCALE_ID, useFactory: currentLocaleId },

    // withComponentInputBinding lets a route parameter arrive as a component input, so a
    // screen can take its eventId without injecting the router.
    provideRouter(routes, withComponentInputBinding()),

    // Order matters: authInterceptor attaches the token to the outgoing request first;
    // refreshOnUnauthorizedInterceptor then gets the chance to retry it once on a 401.
    provideHttpClient(withInterceptors([authInterceptor, refreshOnUnauthorizedInterceptor])),
  ],
};
