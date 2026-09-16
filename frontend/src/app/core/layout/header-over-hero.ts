import { signal } from '@angular/core';

/**
 * True only on `/` while the cover showcase is showing. App reads this to pin the bar
 * over the photograph and drop `.app-main` padding. Every other screen keeps the same
 * ghost wash but the bar stays in flow so titles and lists are not tucked underneath.
 */
export const headerOverHero = signal(false);

/** Whether the primary URL path is the front door (`/`). */
export function isHomePath(url: string): boolean {
  const path = url.split('?')[0]?.split('#')[0] ?? '';
  return path === '' || path === '/';
}

/** Keep the overlay flag aligned with the active route, not page mount timing. */
export function syncHeaderOverHero(url: string): void {
  headerOverHero.set(isHomePath(url));
}
