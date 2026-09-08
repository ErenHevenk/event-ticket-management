import { registerLocaleData } from '@angular/common';
import localeDe from '@angular/common/locales/de';
import localeEnGb from '@angular/common/locales/en-GB';
import localeFr from '@angular/common/locales/fr';
import localeIt from '@angular/common/locales/it';
import localeRu from '@angular/common/locales/ru';
import localeTr from '@angular/common/locales/tr';
import { Language, readStoredLanguage } from './languages';

/**
 * The BCP 47 locale behind each language the switcher offers - one answer to "what does
 * Turkish mean to a formatter", shared by dates and by `formatTry`.
 *
 * English is `en-GB`. Every explicit format in the app is already day-first
 * (`EEEE d MMMM y`), so `en-GB` is what the templates were written against; `en-US` would
 * make the two named formats - `longDate` on the profile and `medium` on my-tickets - read
 * "September 16, 2026" next to rows reading "16 September 2026". Numbers are identical
 * either way.
 */
export const LOCALE_FOR_LANGUAGE: Record<Language, string> = {
  en: 'en-GB',
  tr: 'tr-TR',
  de: 'de-DE',
  ru: 'ru-RU',
  it: 'it-IT',
  fr: 'fr-FR',
};

let registered = false;

/**
 * Teaches Angular the month names, day names and default formats for every language the
 * switcher offers. Without this, `formatDate` throws for any locale but the one compiled in.
 *
 * Only the six are imported: locale data is a real chunk of the bundle and there is no reason
 * to carry the other four hundred.
 *
 * en-GB is one of them, and it has to be. Angular ships en-US data and resolves an
 * unregistered `en-GB` to it by dropping the region - silently, so the map would have read
 * en-GB while every English date came out American. Measured, not assumed: `longDate` was
 * still 'September 16, 2026' until this import existed.
 */
export function registerSupportedLocales(): void {
  if (registered) {
    return;
  }

  registerLocaleData(localeEnGb, 'en-GB');
  registerLocaleData(localeTr, 'tr-TR');
  registerLocaleData(localeDe, 'de-DE');
  registerLocaleData(localeRu, 'ru-RU');
  registerLocaleData(localeIt, 'it-IT');
  registerLocaleData(localeFr, 'fr-FR');

  registered = true;
}

/**
 * The locale Angular formats with for the lifetime of this load.
 *
 * LOCALE_ID is resolved once while the application is being built, so it cannot follow the
 * language signal - it takes whatever was stored. That covers everything Angular formats
 * outside a template pipe of ours: the three `| number` bindings on the feedback and report
 * screens (a 4.5 rating reads `4,5` in Turkish) and the DatePipe staff-check-in injects.
 *
 * Dates in templates do follow the switch, because LocalisedDatePipe reads the signal
 * instead. See ADR-0209 for why the two answers are different.
 */
export function currentLocaleId(): string {
  return LOCALE_FOR_LANGUAGE[readStoredLanguage()];
}
