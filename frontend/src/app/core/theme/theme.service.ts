import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';

// Mirrored in index.html's inline script, which sets the same attribute before Angular
// boots so a returning visitor with an explicit choice never sees a flash of the wrong
// theme. Keep the two in sync if this key or the valid values ever change.
const THEME_STORAGE_KEY = 'eventticket.theme';

export type Theme = 'light' | 'dark';

/**
 * Tracks which theme is showing and lets the visitor override the operating system's own
 * preference. `explicitTheme` is the stored override (null means "follow the OS");
 * `systemPrefersDark` mirrors the OS's live preference, so the toggle stays correct even
 * when nobody has chosen anything. `isDark` folds the two together: an explicit choice
 * always wins, in either direction, over whatever the OS is doing.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly destroyRef = inject(DestroyRef);

  private readonly explicitTheme = signal<Theme | null>(readStoredTheme());
  private readonly systemPrefersDark = signal(matchMedia('(prefers-color-scheme: dark)').matches);

  readonly isDark = computed(() => {
    const explicit = this.explicitTheme();
    return explicit === null ? this.systemPrefersDark() : explicit === 'dark';
  });

  constructor() {
    const media = matchMedia('(prefers-color-scheme: dark)');
    const onChange = (event: MediaQueryListEvent) => this.systemPrefersDark.set(event.matches);
    media.addEventListener('change', onChange);
    // TestBed recreates the root injector per test; without this, each test's ThemeService
    // would leave its listener on the same shared MediaQueryList for the next one to trip.
    this.destroyRef.onDestroy(() => media.removeEventListener('change', onChange));

    applyThemeAttribute(this.explicitTheme());
  }

  toggle(): void {
    // Flips what is actually showing, not the stored override - if nobody has chosen yet
    // and the OS is dark, the first click has to go light, not silently no-op.
    const next: Theme = this.isDark() ? 'light' : 'dark';
    this.explicitTheme.set(next);
    writeStoredTheme(next);
    applyThemeAttribute(next);
  }
}

function readStoredTheme(): Theme | null {
  try {
    const stored = localStorage.getItem(THEME_STORAGE_KEY);
    return stored === 'light' || stored === 'dark' ? stored : null;
  } catch {
    return null;
  }
}

function writeStoredTheme(theme: Theme): void {
  try {
    localStorage.setItem(THEME_STORAGE_KEY, theme);
  } catch {
    // Storage blocked; the choice still applies for the rest of this session.
  }
}

function applyThemeAttribute(theme: Theme | null): void {
  if (theme === null) {
    document.documentElement.removeAttribute('data-theme');
  } else {
    document.documentElement.setAttribute('data-theme', theme);
  }
}
