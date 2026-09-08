import { formatDate, formatNumber } from '@angular/common';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { LANGUAGES } from './languages';
import { LOCALE_FOR_LANGUAGE, currentLocaleId, registerSupportedLocales } from './locales';

const STORAGE_KEY = 'eventticket.language';

describe('locales', () => {
  beforeEach(() => {
    registerSupportedLocales();
    localStorage.removeItem(STORAGE_KEY);
  });

  afterEach(() => localStorage.removeItem(STORAGE_KEY));

  it('has a locale for every language the switcher offers', () => {
    // Two lists that have to agree. A language added to the switcher and not here formats to
    // undefined, which does not throw - it just quietly formats in the default locale.
    for (const { code } of LANGUAGES) {
      expect(LOCALE_FOR_LANGUAGE[code], `${code} has no locale`).toBeTruthy();
    }
  });

  it('has registered data for every one of them', () => {
    // formatDate throws for a locale Angular was never given data for, so this is the check
    // that the import list and the map have not drifted apart.
    for (const { code } of LANGUAGES) {
      expect(
        () => formatDate('2026-09-16T13:00:00Z', 'longDate', LOCALE_FOR_LANGUAGE[code]),
        `${code} has no locale data`,
      ).not.toThrow();
    }
  });

  it('registers en-GB rather than letting it fall back to en-US', () => {
    // Angular resolves an unregistered en-GB to its built-in en-US data by dropping the
    // region, silently. Without the import this reads "September 16, 2026".
    expect(formatDate('2026-09-16T13:00:00Z', 'longDate', 'en-GB')).toBe('16 September 2026');
  });

  describe('the locale Angular is configured with', () => {
    it('follows the stored language', () => {
      localStorage.setItem(STORAGE_KEY, 'tr');

      expect(currentLocaleId()).toBe('tr-TR');
    });

    it('is English when nothing has been stored', () => {
      expect(currentLocaleId()).toBe('en-GB');
    });

    it('is English when the stored value is not a language we offer', () => {
      localStorage.setItem(STORAGE_KEY, 'klingon');

      expect(currentLocaleId()).toBe('en-GB');
    });

    it('is what makes a rating read 4,5 rather than 4.5 in Turkish', () => {
      // The reason LOCALE_ID is provided at all: the three `| number` bindings on the feedback
      // and report screens are not dates and do not go through LocalisedDatePipe.
      localStorage.setItem(STORAGE_KEY, 'tr');

      expect(formatNumber(4.5, currentLocaleId(), '1.1-2')).toBe('4,5');
      expect(formatNumber(4.5, 'en-GB', '1.1-2')).toBe('4.5');
    });
  });
});
