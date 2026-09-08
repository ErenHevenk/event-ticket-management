import { formatDate } from '@angular/common';
import { Pipe, PipeTransform, inject } from '@angular/core';
import { LOCALE_FOR_LANGUAGE, registerSupportedLocales } from './locales';
import { TranslationService } from './translation.service';

/**
 * `date`, but in the language the reader chose.
 *
 * It deliberately takes Angular's pipe name. Sixteen date bindings across nine screens and
 * four owners already say `| date: 'EEE d MMM y'`, and the fix is not about any of them - it
 * is that every one of them was rendering `Wednesday 16 September 2026` on a page that was
 * otherwise entirely German. Swapping the pipe behind the name fixes all sixteen without
 * editing anybody's template, and a component says which one it means in its `imports`.
 *
 * The signature and the format strings are Angular's - this delegates to `formatDate` - so a
 * template reads the same and behaves the same apart from the locale. See ADR-0209.
 *
 * Impure, because the language is a signal and a pure pipe would cache the first answer and
 * never be asked again: the whole point is that dates move when the language does, the same
 * way every label already does. The cost is a call per binding per change detection run,
 * which the memo below reduces to a map lookup for a date that has not changed.
 */
@Pipe({ name: 'date', pure: false })
export class LocalisedDatePipe implements PipeTransform {
  private readonly i18n = inject(TranslationService);

  constructor() {
    // The pipe guarantees its own precondition rather than trusting bootstrap order: formatDate
    // throws for a locale Angular has no data for, and a unit test builds a component without
    // going through main.ts. Idempotent.
    registerSupportedLocales();
  }

  /**
   * Last answer per binding. An impure pipe gets its own instance per binding, so this holds
   * one entry, not a cache that grows.
   */
  private key: string | null = null;
  private formatted: string | null = null;

  transform(
    value: Date | string | number | null | undefined,
    format = 'mediumDate',
    timezone?: string,
  ): string | null {
    if (value === null || value === undefined || value === '') {
      return null;
    }

    const locale = LOCALE_FOR_LANGUAGE[this.i18n.language()];
    const key = `${String(value)}|${format}|${timezone ?? ''}|${locale}`;

    if (key === this.key) {
      return this.formatted;
    }

    this.key = key;

    try {
      this.formatted = formatDate(value, format, locale, timezone);
    } catch {
      // Angular's DatePipe throws on a value it cannot read. A date that cannot be parsed is
      // not a reason to blank the screen it is on, so this renders nothing and leaves the
      // rest of the row intact.
      this.formatted = null;
    }

    return this.formatted;
  }
}
