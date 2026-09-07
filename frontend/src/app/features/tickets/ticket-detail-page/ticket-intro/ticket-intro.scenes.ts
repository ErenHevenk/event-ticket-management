export type TicketIntroSceneId =
  | 'music'
  | 'theatre'
  | 'sports'
  | 'business'
  | 'software'
  | 'outdoors'
  | 'travel'
  | 'celebration';

export interface TicketIntroScene {
  id: TicketIntroSceneId;
  caption: string;
}

const SCENES: Record<TicketIntroSceneId, TicketIntroScene> = {
  music: { id: 'music', caption: 'Warming up for the show…' },
  theatre: { id: 'theatre', caption: 'Taking the stage…' },
  sports: { id: 'sports', caption: 'Getting into the game…' },
  business: { id: 'business', caption: 'Setting up the room…' },
  software: { id: 'software', caption: 'Compiling your seat…' },
  outdoors: { id: 'outdoors', caption: 'Pitching the tent…' },
  travel: { id: 'travel', caption: 'Charting the route…' },
  celebration: { id: 'celebration', caption: 'Getting your ticket ready…' },
};

/**
 * The scene for each category the product ships, keyed by slug (ADR-0208).
 *
 * The slug is the row saying "I am part of the product". A name is not: it is translated on
 * screen and an Admin can rename it, and either of those silently drops a match written
 * against the name. Keyed here, renaming Concert changes nothing and translating it changes
 * nothing.
 *
 * The five shipped categories that are absent - `stand-up`, `festival`, `workshop`,
 * `exhibition`, `cinema` - fall through to `celebration`, which is exactly where their names
 * landed before this. That is deliberate: this change moves what the match reads, not which
 * scene anybody gets. Giving those five scenes of their own is a design question for whoever
 * owns the reveal.
 */
const SCENE_BY_SLUG: Partial<Record<string, TicketIntroSceneId>> = {
  concert: 'music',
  theatre: 'theatre',
  sports: 'sports',
  conference: 'business',
  'nature-walk': 'outdoors',
};

/**
 * The scene behind a ticket, from its event's category.
 *
 * A category is one of two things (ADR-0208). One the product ships carries a slug and is
 * interface text; the scene comes from that slug, so it survives translation and renaming.
 * One an Admin typed carries no slug and is data somebody chose in whatever words they chose -
 * there is nothing stable to key on, so those keep matching on what the name contains, which
 * is what every category did before slugs existed. "Live Music" and "Music" still land
 * together.
 *
 * Anything neither reaches - an Admin category nobody wrote a keyword for, or a slug from a
 * newer server this build has never heard of - still gets a scene: `celebration` is the
 * fallback, not an empty state.
 */
export function sceneFor(category: { name: string; slug: string | null }): TicketIntroScene {
  if (category.slug) {
    return SCENES[SCENE_BY_SLUG[category.slug] ?? 'celebration'];
  }

  const key = category.name.trim().toLowerCase();

  if (key.includes('music') || key.includes('concert')) {
    return SCENES.music;
  }
  if (key.includes('theatre') || key.includes('theater') || key.includes('drama')) {
    return SCENES.theatre;
  }
  if (key.includes('sport')) {
    return SCENES.sports;
  }
  if (key.includes('business') || key.includes('finance') || key.includes('conference')) {
    return SCENES.business;
  }
  if (key.includes('software') || key.includes('tech') || key.includes('code') || key.includes('dev')) {
    return SCENES.software;
  }
  if (key.includes('camp') || key.includes('hik') || key.includes('outdoor') || key.includes('nature')) {
    return SCENES.outdoors;
  }
  if (key.includes('travel') || key.includes('tour') || key.includes('trip')) {
    return SCENES.travel;
  }

  return SCENES.celebration;
}
