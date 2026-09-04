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

/**
 * Categories are free text an organizer types (`docs/API_CONTRACTS.md`), not a fixed enum, so
 * this matches on what the name contains rather than an exact list - "Live Music" and "Music"
 * both land on the same scene. Anything nobody has written a scene for yet still gets one:
 * `celebration` is the fallback, not an empty state.
 */
export function sceneFor(categoryName: string): TicketIntroScene {
  const key = categoryName.trim().toLowerCase();

  if (key.includes('music') || key.includes('concert')) {
    return { id: 'music', caption: 'Warming up for the show…' };
  }
  if (key.includes('theatre') || key.includes('theater') || key.includes('drama')) {
    return { id: 'theatre', caption: 'Taking the stage…' };
  }
  if (key.includes('sport')) {
    return { id: 'sports', caption: 'Getting into the game…' };
  }
  if (key.includes('business') || key.includes('finance') || key.includes('conference')) {
    return { id: 'business', caption: 'Setting up the room…' };
  }
  if (key.includes('software') || key.includes('tech') || key.includes('code') || key.includes('dev')) {
    return { id: 'software', caption: 'Compiling your seat…' };
  }
  if (key.includes('camp') || key.includes('hik') || key.includes('outdoor') || key.includes('nature')) {
    return { id: 'outdoors', caption: 'Pitching the tent…' };
  }
  if (key.includes('travel') || key.includes('tour') || key.includes('trip')) {
    return { id: 'travel', caption: 'Charting the route…' };
  }

  return { id: 'celebration', caption: 'Getting your ticket ready…' };
}
