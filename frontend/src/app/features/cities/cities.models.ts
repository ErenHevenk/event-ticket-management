/** Mirrors CityDto - one of the 81 provinces (ADR-0210). */
export interface City {
  /** The official 1-81 numbering, and the order the API returns them in. */
  /**
   * The row number of the Ministry's alphabetical list, and the order the API answers in.
   *
   * Not a vehicle plate code, though it was called one until #179 - İstanbul is 34 on a car
   * and 40 here. Nothing renders it, and nothing should until it is the real thing.
   */
  ordinal: number;

  /** What to show, and what to send back as a venue's city. Never translated: it is a proper noun. */
  name: string;

  /** Lower-case ASCII, computed by the server. What a typed query is compared against. */
  slug: string;
}

/**
 * Folding what somebody typed, so it can be compared against a city's slug.
 *
 * Mirrors `TurkiyeProvinces.ToSlug`, and the table is the point rather than the folding:
 * `'IĞDIR'.toLowerCase()` is `'iğdir'` in every browser, and `'İstanbul'.toLowerCase()` is an
 * `i` followed by U+0307 - a combining dot that renders invisibly and is not the character in
 * `istanbul`. Either one makes "agri" fail to find Ağrı, or "İstanbul" fail to find itself.
 *
 * Both I and İ fold to `i` here, because somebody typing on an English keyboard and somebody
 * typing on a Turkish one mean the same province.
 *
 * Only the query needs this: each city arrives from the API with its slug already computed, so
 * there is no second copy of the list on this side (ADR-0210).
 */
const FOLD: Record<string, string> = {
  İ: 'i', I: 'i', ı: 'i',
  Ş: 's', ş: 's',
  Ğ: 'g', ğ: 'g',
  Ü: 'u', ü: 'u',
  Ö: 'o', ö: 'o',
  Ç: 'c', ç: 'c',
};

export function citySlug(value: string | null | undefined): string {
  if (!value) {
    return '';
  }

  let slug = '';

  for (const character of value.trim()) {
    if (FOLD[character]) {
      slug += FOLD[character];
    } else if (/\p{L}/u.test(character)) {
      slug += character.toLowerCase();
    }
  }

  return slug;
}

/** The province this names, whatever the spelling, or null. */
export function matchCity(cities: readonly City[], typed: string | null | undefined): City | null {
  const slug = citySlug(typed);

  return slug ? (cities.find((city) => city.slug === slug) ?? null) : null;
}

/**
 * The provinces worth offering for what has been typed so far, in plate-code order.
 *
 * A prefix match rather than "contains": typing `an` should offer Ankara and Antalya, not
 * every province with an `n` in it. An empty query offers all 81, which is what an untouched
 * field should drop down.
 */
export function searchCities(cities: readonly City[], query: string): readonly City[] {
  const slug = citySlug(query);

  return slug ? cities.filter((city) => city.slug.startsWith(slug)) : cities;
}
