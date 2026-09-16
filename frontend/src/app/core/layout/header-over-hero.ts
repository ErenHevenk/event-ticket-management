import { signal } from '@angular/core';

/**
 * True only on `/` while the cover showcase is showing. App reads this to pin the bar
 * over the photograph and drop `.app-main` padding. Every other screen keeps the same
 * ghost wash but the bar stays in flow so titles and lists are not tucked underneath.
 */
export const headerOverHero = signal(false);
