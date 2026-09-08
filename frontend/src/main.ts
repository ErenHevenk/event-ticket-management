import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { registerSupportedLocales } from './app/core/i18n/locales';

// Before bootstrap: Angular throws on formatting a date in a locale whose data it has never
// been given, and LOCALE_ID is read while the application is being built.
registerSupportedLocales();

bootstrapApplication(App, appConfig)
  .catch((err) => console.error(err));
