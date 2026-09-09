import { CATEGORY_SLUGS } from '../../categories/categories.models';

/**
 * Same three founding categories, same keyword fallback as `ticket-intro.videos.ts`'s
 * `LEGACY_VIDEO_BY_KEYWORD` - kept as its own copy rather than a shared import because the two
 * pick different assets (a still frame here, a clip there) for what is otherwise the same
 * category-to-slug question, and `sceneFor` already sets the precedent of each caller owning
 * its own copy.
 */
const LEGACY_POSTER_BY_KEYWORD: ReadonlyArray<readonly [string[], string]> = [
  [['music', 'concert'], 'music'],
  [['business', 'finance', 'conference'], 'business'],
  [['software', 'tech', 'code', 'dev'], 'software'],
];

/**
 * A still frame from the category's own reveal clip, used as the ticket stub's own background
 * image rather than the full-viewport video `TicketIntro` already plays behind the page - see
 * ADR-0305's video update. The stub needs something legible under overlaid text at any scroll
 * position, not something moving, so a frame rather than the clip itself.
 *
 * Same slug-first, name-fallback rule as `videoFor`: a shipped category is keyed on its slug,
 * an Admin-typed or founding one falls back to matching its name, and anything neither reaches
 * gets no poster - the stub's plain surface is the correct empty state, not a guessed image.
 */
export function posterFor(category: { name: string; slug: string | null }): string | null {
  if (category.slug) {
    return (CATEGORY_SLUGS as readonly string[]).includes(category.slug)
      ? `/assets/images/ticket-posters/ticket-poster-${category.slug}.jpg`
      : null;
  }

  const key = category.name.trim().toLowerCase();
  const legacyMatch = LEGACY_POSTER_BY_KEYWORD.find(([keywords]) =>
    keywords.some((keyword) => key.includes(keyword)),
  );

  return legacyMatch ? `/assets/images/ticket-posters/ticket-poster-${legacyMatch[1]}.jpg` : null;
}
