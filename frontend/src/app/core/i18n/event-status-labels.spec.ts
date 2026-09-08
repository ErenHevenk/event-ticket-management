import { describe, expect, it } from 'vitest';
import { EventStatus } from '../../features/events/events.models';
import { LANGUAGES } from './languages';
import { ALL_TRANSLATIONS } from './translations/all-languages';

/**
 * Every event status has a label, in every language.
 *
 * This exists because it already failed once and nothing noticed. `PendingApproval` arrived
 * with the approval gate and its label did not, so an event awaiting approval rendered the
 * literal string `eventStatus.PendingApproval` as its badge - in all five languages, since
 * the English fallback was missing too and there was nothing left to fall back to.
 *
 * Nothing could have caught it. The key is built by an expression rather than written out
 * (`'eventStatus.' + status`), so it is invisible to any check that reads templates looking
 * for literal keys, and the screen renders perfectly happily with a key in it.
 *
 * The `Record<EventStatus, true>` below is the half that keeps this honest: adding a status
 * to the union without adding it here **fails to compile**, so the list cannot silently fall
 * behind the type it is meant to cover. Do not replace it with a plain array.
 */
describe('event status labels', () => {
  const EVERY_STATUS: Record<EventStatus, true> = {
    Draft: true,
    PendingApproval: true,
    Published: true,
    RegistrationClosed: true,
    Completed: true,
    Cancelled: true,
  };

  const statuses = Object.keys(EVERY_STATUS) as EventStatus[];

  it.each(LANGUAGES.map((language) => language.code))('%s has a label for every status', (code) => {
    const missing = statuses.filter((status) => !ALL_TRANSLATIONS[code][`eventStatus.${status}`]);

    expect(missing, `${code} is missing: ${missing.join(', ')}`).toEqual([]);
  });

  it('never falls through to the raw key', () => {
    // The fallback is English, so a status missing there has nothing behind it and the key
    // itself reaches the screen. That is the failure this suite is named after.
    for (const status of statuses) {
      const label = ALL_TRANSLATIONS.en[`eventStatus.${status}`];

      expect(label).toBeTruthy();
      expect(label).not.toContain('eventStatus.');
    }
  });
});
