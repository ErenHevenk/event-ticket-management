import { describe, expect, it } from 'vitest';
import { CATEGORY_SLUGS } from './categories.models';
import { CATEGORY_ICONS, categoryIconFor } from './category-icons';

/** The last entry, which `categoryIconFor` returns for anything it does not recognise. */
const fallbackIcon = CATEGORY_ICONS.at(-1)![1];

/** The markup filed under one keyword, so a test can name the entry it expects. */
const iconUnder = (keyword: string) => CATEGORY_ICONS.find(([key]) => key === keyword)![1];

/** An Admin-typed category: a name somebody chose, and no slug (ADR-0208). */
const typed = (name: string) => ({ name, slug: null });

describe('categoryIconFor', () => {
  describe('the categories the product ships', () => {
    it.each(CATEGORY_SLUGS)('gives %s an icon of its own rather than the fallback', (slug) => {
      // The name is deliberately meaningless: a shipped category is keyed on its slug, so
      // this fails for any slug that has no entry of its own, and says which one.
      expect(categoryIconFor({ name: 'ignored', slug }), `${slug} falls back`).not.toBe(
        fallbackIcon,
      );
    });

    it.each([
      ['stand-up', 'stand-up'],
      ['festival', 'festival'],
      ['concert', 'concert'],
      ['nature-walk', 'nature-walk'],
      ['theatre', 'theatre'],
      ['workshop', 'workshop'],
      ['sports', 'sport'],
      ['exhibition', 'exhibition'],
      ['cinema', 'cinema'],
      ['conference', 'conference'],
    ] as const)('resolves %s to the %s entry, not merely to something', (slug, keyword) => {
      // "Not the fallback" is not enough: `find` takes the first keyword the key contains, so
      // a new entry could shadow an older one - `sports` still has to reach `sport`, and
      // nothing new may intercept `cinema` or `festival` on its way down the list.
      expect(categoryIconFor({ name: 'ignored', slug })).toBe(iconUnder(keyword));
    });

    it('draws a different shape for every one of them', () => {
      // Stronger than "not the fallback", and the guarantee the panel actually needs: it lists
      // all ten at once, so two of them sharing a mark is the same unreadable tile one step
      // along. `concert` is why this is here - the obvious move is to point it at the note
      // already in the list, and the panel also carries an Admin-added "Music" from before the
      // vocabulary existed, which would then be its twin two rows down.
      const icons = CATEGORY_SLUGS.map((slug) => categoryIconFor({ name: 'ignored', slug }));
      expect(new Set(icons).size).toBe(CATEGORY_SLUGS.length);
    });

    it('shares no mark with the categories that predate the vocabulary', () => {
      // Business, Music and Software are Admin-added rows kept because events point at them
      // (ADR-0208), and they sit in the same grid as the ten. Nothing may collide with them.
      const shipped = CATEGORY_SLUGS.map((slug) => categoryIconFor({ name: 'ignored', slug }));
      for (const name of ['Business', 'Music', 'Software']) {
        expect(shipped, `${name} shares a mark with a shipped category`).not.toContain(
          categoryIconFor(typed(name)),
        );
      }
    });

    it('ignores the name entirely once there is a slug', () => {
      // ADR-0208. Concert is Konser in Turkish, and an Admin may rename it; neither may move
      // the icon. A name-matching rule would land these two right only by accident of the
      // English spelling.
      expect(categoryIconFor({ name: 'Konser', slug: 'concert' })).toBe(iconUnder('concert'));
      expect(categoryIconFor({ name: 'Doga yuruyusu', slug: 'nature-walk' })).toBe(
        iconUnder('nature-walk'),
      );
    });

    it('carries nature-walk on the slug, which its display name could not do', () => {
      // The clearest case for keying on the slug: the label is two words, so the name form
      // matches no keyword at all. Nine of the ten would survive a name lookup; this one only
      // has an icon because the slug is what gets read.
      expect(categoryIconFor({ name: 'Nature walk', slug: 'nature-walk' })).toBe(
        iconUnder('nature-walk'),
      );
      expect(categoryIconFor(typed('Nature walk'))).toBe(fallbackIcon);
    });

    it('falls back for a slug from a newer server this build has never heard of', () => {
      expect(categoryIconFor({ name: 'Podcast', slug: 'podcast' })).toBe(fallbackIcon);
    });
  });

  describe('a category an Admin typed', () => {
    it('falls back when the name matches no keyword at all', () => {
      // The path the shipped slugs must not cost us: free text nobody anticipated still gets
      // the generic mark rather than crashing or borrowing someone else's icon.
      expect(categoryIconFor(typed('Sahaf Bulusmasi'))).toBe(fallbackIcon);
    });

    it.each([
      ['Business Breakfast', 'business'],
      ['Food Truck Fest', 'food'],
    ] as const)('matches "%s" on the name, to the %s icon', (name, keyword) => {
      // No slug, so nothing stable to key on: these keep matching on what the name contains,
      // which is what every category did before slugs existed.
      expect(categoryIconFor(typed(name))).toBe(iconUnder(keyword));
    });
  });
});
