import { CATEGORY_SLUGS } from '../../../categories/categories.models';

/**
 * The three founding categories (Business, Music, Software) predate the shipped vocabulary and
 * carry no slug (ADR-0208) - real seeded events still use them, so this is not a theoretical
 * case. Matched on what the name contains, the same keywords `sceneFor`'s own legacy fallback
 * already uses, so a category called "Software" and one called "Tech Talks" land on the same clip.
 */
const LEGACY_VIDEO_BY_KEYWORD: ReadonlyArray<readonly [string[], string]> = [
  [['music', 'concert'], 'music'],
  [['business', 'finance', 'conference'], 'business'],
  [['software', 'tech', 'code', 'dev'], 'software'],
];

/**
 * The looping background video for a ticket's category.
 *
 * A category the product ships carries a slug and gets its own clip, one per shipped category
 * (ADR-0208) - keyed on the slug rather than the name for the same reason `sceneFor` is: a name
 * is translated on screen and an Admin can rename it, so it is not something a file can be
 * pinned to.
 *
 * A category with no slug - an Admin-typed one, or one of the three founding rows that predate
 * the vocabulary - has nothing stable to key on, so it falls back to matching the name the same
 * way `sceneFor`'s own legacy path already does. Anything neither reaches gets no video at all
 * rather than a guessed one - `TicketIntro` renders only the tinted overlay in that case, the
 * same way it already does nothing under `prefers-reduced-motion`. Guessing which clip "feels
 * generic" for a category nobody made one for is a worse default than showing none.
 */
export function videoFor(category: { name: string; slug: string | null }): string | null {
  if (category.slug) {
    return (CATEGORY_SLUGS as readonly string[]).includes(category.slug)
      ? `/assets/videos/ticket-reveal-${category.slug}.mp4`
      : null;
  }

  const key = category.name.trim().toLowerCase();
  const legacyMatch = LEGACY_VIDEO_BY_KEYWORD.find(([keywords]) =>
    keywords.some((keyword) => key.includes(keyword)),
  );

  return legacyMatch ? `/assets/videos/ticket-reveal-${legacyMatch[1]}.mp4` : null;
}
