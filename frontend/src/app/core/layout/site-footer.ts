import { signal } from '@angular/core';
import { urlPath } from './header-over-hero';

/**
 * The staff scanner and the live dashboard are full-screen operational tools. A site footer
 * would steal vertical space at the door and on a wall display nobody scrolls past anyway.
 */
export function shouldHideSiteFooter(url: string): boolean {
  const path = urlPath(url);

  if (path === '/check-in') {
    return true;
  }

  return /^\/events\/[^/]+\/dashboard$/.test(path);
}

export const siteFooterHidden = signal(shouldHideSiteFooter('/'));

export function syncSiteFooter(url: string): void {
  siteFooterHidden.set(shouldHideSiteFooter(url));
}
