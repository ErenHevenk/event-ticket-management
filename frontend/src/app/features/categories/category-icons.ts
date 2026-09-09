/**
 * Keyword -> icon for the discovery panel's category tiles. Matched against the category's
 * **slug** where it has one and its lower-cased name otherwise (ADR-0208).
 *
 * Every one of the ten slugs the product ships resolves to an entry of its own; none of them
 * reaches the fallback. That is a guarantee rather than a coincidence - `category-icons.spec.ts`
 * asserts it slug by slug, so the next change to the vocabulary fails there rather than shipping
 * a tile with the generic mark on it, and no two of them draw the same shape either - the panel
 * shows all ten at once, so a shared mark there is the same failure one step along. The pairs
 * that do share markup - cinema/film, theatre/theater, software/tech - are spellings of one
 * category and are never on screen together.
 *
 * The founding keywords - `business`, `software`, `tech`, `film`, `art`, `food`, `education`,
 * `theater` - are no longer slugs the product ships, and they stay anyway: they are the path
 * that matches an Admin-added category, which is free text somebody typed and has no slug at
 * all (ADR-0208). Covering common words is all that path can do; it does not pretend to know
 * every category anyone could add, and an unmatched name still gets the fallback.
 *
 * The last entry is load-bearing twice over: `other` is a real keyword *and* the fallback,
 * which `categoryIconFor` reads with `at(-1)`. A new entry therefore goes **before** it -
 * appending one silently makes that entry the fallback for everything unrecognised.
 */
export const CATEGORY_ICONS: readonly [string, string][] = [
  ['music', '<svg viewBox="0 0 24 24" fill="none"><path d="M9 18V5l11-2v13" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><circle cx="6.5" cy="18" r="2.5" stroke="currentColor" stroke-width="1.6"/><circle cx="17.5" cy="16" r="2.5" stroke="currentColor" stroke-width="1.6"/></svg>'],
  ['sport', '<svg viewBox="0 0 24 24" fill="none"><circle cx="12" cy="12" r="8.5" stroke="currentColor" stroke-width="1.6"/><path d="M12 3.5v17M3.5 12h17M6 6.5c2 2 4 3 6 3s4-1 6-3M6 17.5c2-2 4-3 6-3s4 1 6 3" stroke="currentColor" stroke-width="1.4"/></svg>'],
  ['business', '<svg viewBox="0 0 24 24" fill="none"><rect x="3.5" y="7.5" width="17" height="12" rx="1.8" stroke="currentColor" stroke-width="1.6"/><path d="M8.5 7.5V6a2 2 0 0 1 2-2h3a2 2 0 0 1 2 2v1.5" stroke="currentColor" stroke-width="1.6"/></svg>'],
  ['software', '<svg viewBox="0 0 24 24" fill="none"><path d="M8.5 8 4 12l4.5 4M15.5 8l4.5 4-4.5 4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>'],
  ['tech', '<svg viewBox="0 0 24 24" fill="none"><path d="M8.5 8 4 12l4.5 4M15.5 8l4.5 4-4.5 4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>'],
  ['film', '<svg viewBox="0 0 24 24" fill="none"><rect x="3.5" y="6" width="17" height="13" rx="1.8" stroke="currentColor" stroke-width="1.6"/><path d="M3.5 10h17M7.5 6 5.5 10M13 6l-2 4M18.5 6l-2 4" stroke="currentColor" stroke-width="1.4"/></svg>'],
  ['cinema', '<svg viewBox="0 0 24 24" fill="none"><rect x="3.5" y="6" width="17" height="13" rx="1.8" stroke="currentColor" stroke-width="1.6"/><path d="M3.5 10h17M7.5 6 5.5 10M13 6l-2 4M18.5 6l-2 4" stroke="currentColor" stroke-width="1.4"/></svg>'],
  ['theatre', '<svg viewBox="0 0 24 24" fill="none"><path d="M9 9.5a3 3 0 1 0 6 0" stroke="currentColor" stroke-width="1.6"/><path d="M4 6c0 5 2 6 3.5 6S9 11 9 8.5 7.5 4 4 4v2ZM20 6c0 5-2 6-3.5 6S15 11 15 8.5 16.5 4 20 4v2Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>'],
  ['theater', '<svg viewBox="0 0 24 24" fill="none"><path d="M9 9.5a3 3 0 1 0 6 0" stroke="currentColor" stroke-width="1.6"/><path d="M4 6c0 5 2 6 3.5 6S9 11 9 8.5 7.5 4 4 4v2ZM20 6c0 5-2 6-3.5 6S15 11 15 8.5 16.5 4 20 4v2Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>'],
  ['art', '<svg viewBox="0 0 24 24" fill="none"><path d="M12 3.5c-4.7 0-8.5 3.6-8.5 8s3.4 7.5 7 7.2c.6 0 .9-.5.6-1-.4-.7 0-1.6.9-1.7h1.7c2.7 0 5.3-2.1 5.3-5.5 0-3.9-3.2-7-7-7Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/><circle cx="8" cy="11" r="1" fill="currentColor"/><circle cx="11.5" cy="8" r="1" fill="currentColor"/><circle cx="15" cy="10" r="1" fill="currentColor"/></svg>'],
  ['food', '<svg viewBox="0 0 24 24" fill="none"><path d="M6 3.5v8M4.5 3.5v5a1.5 1.5 0 0 0 3 0v-5M18.5 3.5c-2 0-3 2-3 5s1 4 3 4v8" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><path d="M6 11.5v9" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg>'],
  ['education', '<svg viewBox="0 0 24 24" fill="none"><path d="M12 4 2.5 8.5 12 13l9.5-4.5L12 4Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/><path d="M6 10.5V16c0 1.5 2.7 3 6 3s6-1.5 6-3v-5.5" stroke="currentColor" stroke-width="1.5"/></svg>'],
  ['festival', '<svg viewBox="0 0 24 24" fill="none"><path d="M12 3v2.5M5 8l1.8 1.5M19 8l-1.8 1.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/><path d="M12 6.5 5 20.5h14L12 6.5Z" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"/></svg>'],
  ['concert', '<svg viewBox="0 0 24 24" fill="none"><path d="M3.5 9.5h3l5-4.5v14l-5-4.5h-3a1 1 0 0 1-1-1v-3a1 1 0 0 1 1-1Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/><path d="M15.5 9a4.5 4.5 0 0 1 0 6M18.5 6.5a8.5 8.5 0 0 1 0 11" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/></svg>'],
  ['stand-up', '<svg viewBox="0 0 24 24" fill="none"><rect x="9.5" y="2.5" width="5" height="10" rx="2.5" stroke="currentColor" stroke-width="1.6"/><path d="M6 11a6 6 0 0 0 12 0M12 17v3.5M9 20.5h6" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg>'],
  ['nature-walk', '<svg viewBox="0 0 24 24" fill="none"><path d="m2.5 17 5.5-8.5 3.5 5.5 2.5-3.5 7.5 6.5H2.5Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/><path d="M3.5 20.5c3-1.2 5.5-1.2 8.5 0s5.5 1.2 8.5 0" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/><circle cx="17.5" cy="5.5" r="1.4" fill="currentColor"/></svg>'],
  ['workshop', '<svg viewBox="0 0 24 24" fill="none"><path d="M15.5 3.5a4.5 4.5 0 0 0-3.7 7l-7.4 7.4a1.9 1.9 0 0 0 2.7 2.7l7.4-7.4a4.5 4.5 0 0 0 5.4-5.9l-2.7 2.7-2.5-.7-.7-2.5 2.7-2.7a4.5 4.5 0 0 0-1.2-.6Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>'],
  ['exhibition', '<svg viewBox="0 0 24 24" fill="none"><path d="M12 2.5V5" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/><rect x="4" y="5" width="16" height="14" rx="1.6" stroke="currentColor" stroke-width="1.6"/><path d="m7 16 3.5-5 2.5 3.5 2-2.5 2 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/></svg>'],
  ['conference', '<svg viewBox="0 0 24 24" fill="none"><rect x="3.5" y="3.5" width="17" height="11" rx="1.6" stroke="currentColor" stroke-width="1.6"/><path d="M7.5 11.5V9M11 11.5V6.5M14.5 11.5v-3.5" stroke="currentColor" stroke-width="1.5" stroke-linecap="round"/><path d="M12 14.5v2.5M7.5 20.5 12 17l4.5 3.5" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"/></svg>'],
  ['other', '<svg viewBox="0 0 24 24" fill="none"><path d="M4 12 12 4l8 8-8 8-8-8Z" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"/><circle cx="9" cy="9" r="1.1" fill="currentColor"/></svg>'],
];

/**
 * The raw markup for a category's tile icon.
 *
 * Keyed on the slug where there is one, so renaming a shipped category - or translating its
 * label - cannot silently drop its icon (ADR-0208). Falls back to the name for an
 * Admin-added category, which is the only kind without a slug.
 *
 * Nine of the ten resolve the same way through either door, so keying on the slug moves no
 * icon that was already right. `nature-walk` is the tenth and the point: its display name is
 * two words, so the name would reach nothing and the slug reaches its icon. A rename or a
 * translation does the same thing to the other nine.
 */
export function categoryIconFor(category: { name: string; slug: string | null }): string {
  const key = (category.slug ?? category.name).toLowerCase();
  const match = CATEGORY_ICONS.find(([keyword]) => key.includes(keyword));
  return (match ?? CATEGORY_ICONS.at(-1)!)[1];
}
