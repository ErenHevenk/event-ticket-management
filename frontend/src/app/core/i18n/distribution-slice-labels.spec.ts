import { describe, expect, it } from 'vitest';
import { Language, LANGUAGES } from './languages';
import { TRANSLATIONS } from './translations';

/**
 * Every dashboard pie slice has a label, in every language.
 *
 * The same shape as `event-status-labels.spec.ts`, and for the same reason: the key is built
 * by an expression rather than written out (`'dashboard.slice.' + slice.key` in
 * `distribution-charts.ts`), so it is invisible to any check that reads templates looking for
 * literal keys, and a pie renders perfectly happily with `dashboard.slice.France` as a legend
 * entry.
 *
 * The nationalities are not a list typed out here. **ADR-0019 says the nationality vocabulary
 * is one entry per language the app offers, plus `Other`**, so this derives them from
 * `Language` - and `Record<Language, string>` means adding a seventh language to that union
 * **fails to compile** until somebody names its nationality. That is the rule enforced rather
 * than restated, which matters because the rule has already come apart once: French was added
 * as the sixth language while the vocabulary still held five, and every French participant
 * charted as `Other`.
 *
 * The backend half of the same guard is
 * `AttendeeDistributionAggregatorTests.The_vocabulary_is_the_six_languages_in_order_plus_Other`.
 * Both have to move together; either one alone lets the two sides drift apart.
 */
describe('distribution slice labels', () => {
  const NATIONALITY_OF: Record<Language, string> = {
    en: 'UnitedKingdom',
    tr: 'Turkiye',
    de: 'Deutschland',
    ru: 'Russia',
    it: 'Italia',
    fr: 'France',
  };

  const sliceKeys = [
    ...Object.values(NATIONALITY_OF),
    'Other',
    'Female',
    'Male',
    'PreferNotToSay',
    'Under18',
    'Age18to24',
    'Age25to34',
    'Age35to44',
    'Age45to54',
    'Age55Plus',
  ];

  it.each(LANGUAGES.map((language) => language.code))('%s has a label for every slice', (code) => {
    const missing = sliceKeys.filter((key) => !TRANSLATIONS[code][`dashboard.slice.${key}`]);

    expect(missing, `${code} is missing: ${missing.join(', ')}`).toEqual([]);
  });

  it('has a nationality for every language the app offers', () => {
    // Guards the direction the type cannot: a language present in LANGUAGES but absent from
    // the map above. The Record catches the reverse.
    const unmapped = LANGUAGES.filter((language) => !NATIONALITY_OF[language.code]);

    expect(unmapped.map((language) => language.code)).toEqual([]);
  });

  it('never falls through to the raw key', () => {
    // English is the fallback, so a slice missing there has nothing behind it and the key
    // itself reaches the legend.
    for (const key of sliceKeys) {
      const label = TRANSLATIONS.en[`dashboard.slice.${key}`];

      expect(label, `en is missing dashboard.slice.${key}`).toBeTruthy();
      expect(label).not.toContain('dashboard.slice.');
    }
  });
});
