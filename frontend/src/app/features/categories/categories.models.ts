import { TranslationService } from '../../core/i18n/translation.service';

/** Mirrors CategoryDto. */
export interface Category {
  id: string;
  name: string;

  /**
   * The machine key for a category the product ships, or null for one an Admin added.
   * See ADR-0208.
   */
  slug: string | null;
}

/** Mirrors CreateCategoryRequest and UpdateCategoryRequest, which have the same shape. */
export interface CategoryWriteRequest {
  name: string;
}

/**
 * What a category is called on screen.
 *
 * The ten the product ships carry a slug and are interface text, so they read in the chosen
 * language. Anything an Admin typed is data somebody chose, in whatever language they chose,
 * and is shown exactly as typed - that is the correct behaviour rather than a gap (ADR-0208).
 *
 * The fallback covers both: no slug at all, and a slug this build has no label for, which is
 * what a newer server talking to an older client looks like.
 */
export function categoryLabel(
  i18n: TranslationService,
  category: { name: string; slug: string | null },
): string {
  if (!category.slug) {
    return category.name;
  }

  const key = `category.${category.slug}`;
  const label = i18n.t(key);

  return label === key ? category.name : label;
}

/**
 * The slugs of the categories the product ships, mirroring `CategoryVocabulary` on the server
 * (ADR-0020 §8, ADR-0208).
 *
 * Here so `computed-label-keys.spec.ts` can assert every one of them has a label in every
 * language. Without that, adding an eleventh category means a discovery tile reading
 * `category.podcast` and nothing anywhere noticing - the key is built by an expression, so no
 * check that reads templates for literal keys can see it.
 */
export const CATEGORY_SLUGS = [
  'stand-up',
  'festival',
  'concert',
  'nature-walk',
  'theatre',
  'workshop',
  'sports',
  'exhibition',
  'cinema',
  'conference',
] as const;

/**
 * The same label rule for an event's category, which arrives as two flat fields rather than a
 * `Category`. Separate from `categoryLabel` only because the property names differ; the rule
 * they apply is identical, and deliberately shares one implementation so the card, the detail,
 * the discovery tile and the report table cannot come to disagree about what a category is called.
 */
export function eventCategoryLabel(
  i18n: TranslationService,
  event: { categoryName: string; categorySlug: string | null },
): string {
  return categoryLabel(i18n, { name: event.categoryName, slug: event.categorySlug });
}
