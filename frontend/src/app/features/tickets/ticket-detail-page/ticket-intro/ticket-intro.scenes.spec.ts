import { describe, expect, it } from 'vitest';
import { CATEGORY_SLUGS } from '../../../categories/categories.models';
import { sceneFor } from './ticket-intro.scenes';

/** An Admin-typed category: a name somebody chose, and no slug (ADR-0208). */
const typed = (name: string) => ({ name, slug: null });

describe('sceneFor', () => {
  describe('a category the product ships', () => {
    it.each([
      ['concert', 'music'],
      ['theatre', 'theatre'],
      ['sports', 'sports'],
      ['conference', 'business'],
      ['nature-walk', 'outdoors'],
    ] as const)('gives %s the %s scene, from the slug', (slug, expectedSceneId) => {
      expect(sceneFor({ name: 'anything at all', slug }).id).toBe(expectedSceneId);
    });

    it('ignores the name entirely once there is a slug', () => {
      // The point of the change. Concert is Konser in Turkish and Konzert in German, and an
      // Admin may rename it; none of that may move the scene. A name-matching rule would put
      // this one on `music` only by accident of the English spelling.
      expect(sceneFor({ name: 'Konser', slug: 'concert' }).id).toBe('music');
      expect(sceneFor({ name: 'Doğa yürüyüşü', slug: 'nature-walk' }).id).toBe('outdoors');
      expect(sceneFor({ name: 'Tiyatro', slug: 'theatre' }).id).toBe('theatre');
    });

    it('gives every shipped slug a scene rather than crashing on one it has no entry for', () => {
      // The five without an entry - stand-up, festival, workshop, exhibition, cinema - land on
      // celebration, which is where their names landed before this too.
      for (const slug of CATEGORY_SLUGS) {
        expect(sceneFor({ name: 'ignored', slug }).id).toBeTruthy();
      }
    });

    it('falls back for a slug from a newer server this build has never heard of', () => {
      expect(sceneFor({ name: 'Podcast', slug: 'podcast' }).id).toBe('celebration');
    });
  });

  describe('a category an Admin typed', () => {
    // No slug, so nothing stable to key on: these keep matching on what the name contains,
    // which is what every category did before slugs existed.
    it.each([
      ['Music', 'music'],
      ['Live Music', 'music'],
      ['music', 'music'],
      ['Theatre', 'theatre'],
      ['Theater', 'theatre'],
      ['Drama Club', 'theatre'],
      ['Sports', 'sports'],
      ['Esports', 'sports'],
      ['Business', 'business'],
      ['Finance', 'business'],
      ['Conference', 'business'],
      ['Software', 'software'],
      ['Tech Talks', 'software'],
      ['Developer Meetup', 'software'],
    ] as const)('matches "%s" to the %s scene', (categoryName, expectedSceneId) => {
      expect(sceneFor(typed(categoryName)).id).toBe(expectedSceneId);
    });

    it('still gives the three seeded rows the scenes they have today', () => {
      // Business, Music and Software are the founding rows: they have events, so ADR-0208's
      // migration kept them and they carry no slug. Nothing about them may change.
      expect(sceneFor(typed('Business')).id).toBe('business');
      expect(sceneFor(typed('Music')).id).toBe('music');
      expect(sceneFor(typed('Software')).id).toBe('software');
    });

    it('falls back to celebration for a category nothing else matches', () => {
      expect(sceneFor(typed('Cooking')).id).toBe('celebration');
    });

    it('ignores surrounding whitespace', () => {
      expect(sceneFor(typed('  Music  ')).id).toBe('music');
    });
  });

  it('gives every scene its own caption', () => {
    const captions = new Set(
      ['Music', 'Theatre', 'Sports', 'Business', 'Software', 'Cooking'].map(
        (name) => sceneFor(typed(name)).caption,
      ),
    );

    expect(captions.size).toBe(6);
  });

  it('gives a slug and its English name the same scene, so nothing moves today', () => {
    // The check this change had to pass before it could land: every shipped category resolves
    // to the same scene through its slug as it did through its name. If one of these ever
    // disagrees, the slug map is the answer and the name was the accident - but a reviewer
    // should be told, not surprised.
    const shipped: ReadonlyArray<readonly [string, string]> = [
      ['stand-up', 'Stand-up'],
      ['festival', 'Festival'],
      ['concert', 'Concert'],
      ['nature-walk', 'Nature walk'],
      ['theatre', 'Theatre'],
      ['workshop', 'Workshop'],
      ['sports', 'Sports'],
      ['exhibition', 'Exhibition'],
      ['cinema', 'Cinema'],
      ['conference', 'Conference'],
    ];

    for (const [slug, name] of shipped) {
      expect(sceneFor({ name, slug }).id, `${slug} moved scene`).toBe(sceneFor(typed(name)).id);
    }
  });
});
