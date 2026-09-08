import { describe, expect, it } from 'vitest';
import { City, citySlug, matchCity, searchCities } from './cities.models';

// vite/client is not in the app's tsconfig, and adding it there for one spec would be a
// bigger change than the spec. This says only what is used.
declare global {
  interface ImportMeta {
    glob(
      pattern: string,
      options: { query: string; import: string; eager: true },
    ): Record<string, string>;
  }
}

/**
 * The browser's half of the province list, which is the half that is deliberately empty.
 *
 * The list lives on the server and arrives from `GET /api/cities` (ADR-0210). A second copy
 * written out in TypeScript is the failure mode #117 showed: `Nationality` was an enum and
 * `NationalityOrder` a string array, nothing connected them, and they drifted into a dashboard
 * slice nobody could select. So the guard below is not "are the 81 correct here" - it is
 * "there are no 81 here".
 */
describe('the province list on this side', () => {
  /**
   * Every shipped source file, read at build time by Vite. Specs are excluded: they are
   * allowed their fixtures, and this is about the application.
   */
  // Written out in full on purpose: Vite replaces `import.meta.glob` during transformation
  // and only recognises the literal form, so it cannot be destructured or aliased.
  const SOURCES = import.meta.glob('/src/app/**/*.{ts,html}', {
    query: '?raw',
    import: 'default',
    eager: true,
  });

  /**
   * Distinctive enough that a file containing several of them is holding a list rather than
   * mentioning a city. Nobody writes Afyonkarahisar and Kahramanmaraş in the same file by
   * accident.
   */
  const TELLTALE = [
    'Afyonkarahisar',
    'Kahramanmaraş',
    'Zonguldak',
    'Gümüşhane',
    'Şanlıurfa',
    'Kırşehir',
    'Osmaniye',
  ];

  it('is not written out anywhere in the application', () => {
    const offenders = Object.entries(SOURCES)
      .filter(([path]) => !path.endsWith('.spec.ts'))
      .map(([path, contents]) => ({
        path,
        hits: TELLTALE.filter((city) => contents.includes(city)),
      }))
      .filter((file) => file.hits.length >= 3)
      .map((file) => `${file.path} (${file.hits.join(', ')})`);

    expect(
      offenders,
      `a second copy of the province list has appeared - it belongs on the server, and this side asks GET /api/cities for it:\n  ${offenders.join('\n  ')}`,
    ).toEqual([]);
  });

  // --- the fold, which is the only province knowledge this side has ------------------------

  const CITIES: City[] = [
    { plateCode: 4, name: 'Ağrı', slug: 'agri' },
    { plateCode: 7, name: 'Ankara', slug: 'ankara' },
    { plateCode: 35, name: 'Antalya', slug: 'antalya' },
    { plateCode: 39, name: 'Isparta', slug: 'isparta' },
    { plateCode: 40, name: 'İstanbul', slug: 'istanbul' },
  ];

  it.each([
    ['İstanbul', 'istanbul'],
    ['ISTANBUL', 'istanbul'],
    ['istanbul', 'istanbul'],
    ['ıstanbul', 'istanbul'],
    ['Ağrı', 'agri'],
    ['AĞRI', 'agri'],
    ['agri', 'agri'],
    ['Isparta', 'isparta'],
    ['  Ankara  ', 'ankara'],
  ])('folds %s to %s', (typed, slug) => {
    expect(citySlug(typed)).toBe(slug);
  });

  it('does not fold the way toLowerCase does', () => {
    // 'İstanbul'.toLowerCase() is an i followed by U+0307 - a combining dot that renders
    // invisibly and is not the character in 'istanbul'. This is why the table exists.
    expect('İstanbul'.toLowerCase()).not.toBe('istanbul');
    expect(citySlug('İstanbul')).toBe('istanbul');
    expect('AĞRI'.toLowerCase()).not.toBe('agri');
    expect(citySlug('AĞRI')).toBe('agri');
  });

  it.each(['istanbul', 'ISTANBUL', 'İstanbul', 'ıstanbul'])('matches %s to one province', (typed) => {
    expect(matchCity(CITIES, typed)?.name).toBe('İstanbul');
  });

  it.each(['Atlantis', 'Konyaaltı', '', '   ', null, undefined])(
    'matches %s to nothing',
    (typed) => {
      expect(matchCity(CITIES, typed)).toBeNull();
    },
  );

  it('offers everything for an empty query and narrows on a prefix', () => {
    expect(searchCities(CITIES, '')).toHaveLength(CITIES.length);
    expect(searchCities(CITIES, 'an').map((city) => city.name)).toEqual(['Ankara', 'Antalya']);
    expect(searchCities(CITIES, 'is').map((city) => city.name)).toEqual(['Isparta', 'İstanbul']);
  });

  it('narrows on a prefix rather than on any substring', () => {
    // "an" should offer Ankara and Antalya, not every province with an n in it.
    expect(searchCities(CITIES, 'ra').map((city) => city.name)).toEqual([]);
  });
});
