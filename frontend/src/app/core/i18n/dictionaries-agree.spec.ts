import { describe, expect, it } from 'vitest';
import { Language, LANGUAGES } from './languages';
// The eager assembly of all six, which exists for exactly this kind of check (ADR-0023).
// TranslationService itself never reads it - it loads one language's chunk at a time.
import { TRANSLATIONS } from './translations';

/**
 * The six dictionaries carry the same keys.
 *
 * ADR-0023 split one file into six, and keeps them in step **by hand**: every feature that adds
 * a string adds it six times, and every merge that touches translations resolves six files
 * instead of one. There was no net under that, and the failure it lets through is silent -
 * `t()` falls back to English and then to the key itself, so a language that has quietly lost a
 * string renders either an English sentence on a Turkish page or the raw key, and **no test
 * anywhere goes red**.
 *
 * That is measured, not supposed. Deleting a single key from `translations.tr.ts` during the
 * review of #183 left the suite at 688 of 688 passing. This file is the difference between
 * that being caught in a second and being found by a reader.
 *
 * What it deliberately does not check is that a translation *differs* from English. Plenty
 * legitimately coincide - `CVV`, `Email`, a proper noun - so a global "no language reads
 * English" rule would be a false-positive machine. A feature that wants that guarantee for its
 * own keys writes it for its own keys, the way the event form does for its photograph fields.
 */
describe('the six dictionaries agree', () => {
  const english = TRANSLATIONS.en;
  const englishKeys = Object.keys(english).sort();

  const others = LANGUAGES.map((language) => language.code).filter(
    (code): code is Language => code !== 'en',
  );

  it('covers every language the switcher offers', () => {
    // The control for everything below: assertions that iterate an empty list pass loudly.
    expect(others).toHaveLength(5);
    expect(englishKeys.length).toBeGreaterThan(100);
  });

  it.each(others)('%s carries every key English carries', (code) => {
    const missing = englishKeys.filter((key) => !(key in TRANSLATIONS[code]));

    // By name, not by count: a count tells you something is wrong, a name tells you what.
    expect(missing, `${code} is missing ${missing.length} key(s)`).toEqual([]);
  });

  it.each(others)('%s carries no key English does not', (code) => {
    const extra = Object.keys(TRANSLATIONS[code])
      .filter((key) => !(key in english))
      .sort();

    // A key only one language has is either a typo in that file or a string somebody forgot to
    // add to the other five. Both are worth failing on, and neither shows up on screen.
    expect(extra, `${code} has ${extra.length} key(s) English does not`).toEqual([]);
  });

  it.each(LANGUAGES.map((language) => language.code))('%s has nothing blank', (code) => {
    const blank = Object.entries(TRANSLATIONS[code])
      .filter(([, value]) => value.trim() === '')
      .map(([key]) => key)
      .sort();

    // An empty string is not a missing key: `t()` finds it, returns it, and the screen renders
    // nothing at all rather than falling back to English. The one shape worse than a raw key.
    expect(blank, `${code} has ${blank.length} blank value(s)`).toEqual([]);
  });
});
