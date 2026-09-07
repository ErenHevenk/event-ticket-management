import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Language } from './languages';

/**
 * A flag as flat colour shapes, not an emoji.
 *
 * Regional-indicator flag emoji render as an actual flag on most platforms, but not on
 * Windows in most browser/font combinations - there it falls back to the two-letter country
 * code as plain text, which is what sent the language switcher's badges back for a fix. SVG
 * has no such fallback: it draws the same shapes everywhere.
 */
@Component({
  selector: 'app-flag-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (code()) {
      @case ('en') {
        <svg viewBox="0 0 20 20" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <rect width="20" height="20" fill="#012169" />
          <path d="M0 0 L20 20 M20 0 L0 20" stroke="#fff" stroke-width="4" />
          <path d="M0 0 L20 20 M20 0 L0 20" stroke="#C8102E" stroke-width="1.8" />
          <path d="M10 0 V20 M0 10 H20" stroke="#fff" stroke-width="6" />
          <path d="M10 0 V20 M0 10 H20" stroke="#C8102E" stroke-width="3.2" />
        </svg>
      }
      @case ('tr') {
        <svg viewBox="0 0 20 20" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <rect width="20" height="20" fill="#E30A17" />
          <circle cx="8.3" cy="10" r="5" fill="#fff" />
          <circle cx="9.9" cy="10" r="4" fill="#E30A17" />
          <path
            fill="#fff"
            d="M14.3 7.4 15 9.6 17.3 9.6 15.4 10.9 16.1 13.1 14.3 11.7 12.5 13.1 13.2 10.9 11.3 9.6 13.6 9.6 Z"
          />
        </svg>
      }
      @case ('de') {
        <svg viewBox="0 0 20 20" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <rect width="20" height="6.67" fill="#000" />
          <rect y="6.67" width="20" height="6.67" fill="#DD0000" />
          <rect y="13.33" width="20" height="6.67" fill="#FFCE00" />
        </svg>
      }
      @case ('ru') {
        <svg viewBox="0 0 20 20" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <rect width="20" height="6.67" fill="#fff" />
          <rect y="6.67" width="20" height="6.67" fill="#0039A6" />
          <rect y="13.33" width="20" height="6.67" fill="#D52B1E" />
        </svg>
      }
      @case ('it') {
        <svg viewBox="0 0 20 20" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <rect width="6.67" height="20" fill="#009246" />
          <rect x="6.67" width="6.67" height="20" fill="#fff" />
          <rect x="13.33" width="6.67" height="20" fill="#CE2B37" />
        </svg>
      }
      @case ('fr') {
        <svg viewBox="0 0 20 20" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <rect width="6.67" height="20" fill="#0055A4" />
          <rect x="6.67" width="6.67" height="20" fill="#fff" />
          <rect x="13.33" width="6.67" height="20" fill="#EF4135" />
        </svg>
      }
    }
  `,
  styles: `
    :host {
      display: block;
      width: 100%;
      height: 100%;
    }

    svg {
      display: block;
      width: 100%;
      height: 100%;
    }
  `,
})
export class FlagIcon {
  readonly code = input.required<Language>();
}
