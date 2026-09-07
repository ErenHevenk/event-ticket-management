import { Component, computed, effect, inject, signal } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { destinationsFor } from './core/navigation/navigation';
import { ThemeService } from './core/theme/theme.service';
import { FlagIcon } from './core/i18n/flag-icon';
import { LANGUAGES, Language } from './core/i18n/languages';
import { TranslationService } from './core/i18n/translation.service';
import { CategoriesApiService } from './features/categories/categories-api.service';
import { Category, categoryLabel } from './features/categories/categories.models';
import { VenuesApiService } from './features/venues/venues-api.service';

/**
 * Keyword -> icon for the discovery panel's category tiles. Matched against the category's
 * **slug** where it has one and its lower-cased name otherwise (ADR-0208); the last entry is
 * the fallback every unmatched category resolves to, not a real keyword search target.
 *
 * An Admin-added category is free text somebody typed, so this covers common words rather
 * than pretending to know every category anyone could add. The ten the product ships are not
 * free text, though, and six of them - `concert`, `conference`, `exhibition`, `nature-walk`,
 * `stand-up`, `workshop` - currently fall through to the fallback. Those want real icons, but
 * choosing them is the panel's design rather than this change.
 */
const CATEGORY_ICONS: readonly [string, string][] = [
  ['music', '<svg viewBox="0 0 24 24" fill="none"><path d="M9 18V5l11-2v13" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><circle cx="6.5" cy="18" r="2.5" stroke="currentColor" stroke-width="1.6"/><circle cx="17.5" cy="16" r="2.5" stroke="currentColor" stroke-width="1.6"/></svg>'],
  ['sport', '<svg viewBox="0 0 24 24" fill="none"><circle cx="12" cy="12" r="8.5" stroke="currentColor" stroke-width="1.6"/><path d="M12 3.5v17M3.5 12h17M6 6.5c2 2 4 3 6 3s4-1 6-3M6 17.5c2-2 4-3 6-3s4 1 6 3" stroke="currentColor" stroke-width="1.4"/></svg>'],
  ['business', '<svg viewBox="0 0 24 24" fill="none"><rect x="3.5" y="7.5" width="17" height="12" rx="1.8" stroke="currentColor" stroke-width="1.6"/><path d="M8.5 7.5V6a2 2 0 0 1 2-2h3a2 2 0 0 1 2 2v1.5" stroke="currentColor" stroke-width="1.6"/></svg>'],
  ['software', '<svg viewBox="0 0 24 24" fill="none"><path d="M8.5 8 4 12l4.5 4M15.5 8l4.5 4-4.5 4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>'],
  ['tech', '<svg viewBox="0 0 24 24" fill="none"><path d="M8.5 8 4 12l4.5 4M15.5 8l4.5 4-4.5 4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>'],
  ['film', '<svg viewBox="0 0 24 24" fill="none"><rect x="3.5" y="6" width="17" height="13" rx="1.8" stroke="currentColor" stroke-width="1.6"/><path d="M3.5 10h17M7.5 6 5.5 10M13 6l-2 4M18.5 6l-2 4" stroke="currentColor" stroke-width="1.4"/></svg>'],
  ['cinema', '<svg viewBox="0 0 24 24" fill="none"><rect x="3.5" y="6" width="17" height="13" rx="1.8" stroke="currentColor" stroke-width="1.6"/><path d="M3.5 10h17M7.5 6 5.5 10M13 6l-2 4M18.5 6l-2 4" stroke="currentColor" stroke-width="1.4"/></svg>'],
  ['theatre', '<svg viewBox="0 0 24 24" fill="none"><path d="M9 9.5a3 3 0 1 0 6 0" stroke="currentColor" stroke-width="1.6"/><path d="M4 6c0 5 2 6 3.5 6S9 11 9 8.5 7.5 4 4 4v2ZM20 6c0 5-2 6-3.5 6S15 11 15 8.5 16.5 4 20 4v2Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>'],
  ['theater', '<svg viewBox="0 0 24 24" fill="none"><path d="M9 9.5a3 3 0 1 0 6 0" stroke="currentColor" stroke-width="1.6"/><path d="M4 6c0 5 2 6 3.5 6S9 11 9 8.5 7.5 4 4 4v2ZM20 6c0 5-2 6-3.5 6S15 11 15 8.5 16.5 4 20 4v2Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>'],
  ['art', '<svg viewBox="0 0 24 24" fill="none"><path d="M12 3.5c-4.7 0-8.5 3.6-8.5 8s3.4 7.5 7 7.2c.6 0 .9-.5.6-1-.4-.7 0-1.6.9-1.7h1.7c2.7 0 5.3-2.1 5.3-5.5 0-3.9-3.2-7-7-7Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/><circle cx="8" cy="11" r="1" fill="currentColor"/><circle cx="11.5" cy="8" r="1" fill="currentColor"/><circle cx="15" cy="10" r="1" fill="currentColor"/></svg>'],
  ['food', '<svg viewBox="0 0 24 24" fill="none"><path d="M6 3.5v8M4.5 3.5v5a1.5 1.5 0 0 0 3 0v-5M18.5 3.5c-2 0-3 2-3 5s1 4 3 4v8" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/><path d="M6 11.5v9" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg>'],
  ['education', '<svg viewBox="0 0 24 24" fill="none"><path d="M12 4 2.5 8.5 12 13l9.5-4.5L12 4Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/><path d="M6 10.5V16c0 1.5 2.7 3 6 3s6-1.5 6-3v-5.5" stroke="currentColor" stroke-width="1.5"/></svg>'],
  ['festival', '<svg viewBox="0 0 24 24" fill="none"><path d="M12 3v2.5M5 8l1.8 1.5M19 8l-1.8 1.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/><path d="M12 6.5 5 20.5h14L12 6.5Z" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"/></svg>'],
  ['other', '<svg viewBox="0 0 24 24" fill="none"><path d="M4 12 12 4l8 8-8 8-8-8Z" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"/><circle cx="9" cy="9" r="1.1" fill="currentColor"/></svg>'],
];

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FlagIcon],
  selector: 'app-root',
  // Two files, one component. `anyComponentStyle` is a per-stylesheet budget, and this one
  // grew past its 8kB error ceiling and failed the build (#103). The discovery panel is the
  // largest self-contained block in it and every selector in it shares one prefix, so it is
  // the clean seam - the split is by size, not by meaning, and both are compiled and scoped
  // to this component exactly as one file would be.
  //
  // Worth being honest that this moves the number rather than reduces it: the browser still
  // parses the same CSS. It buys room, and what it is really pointing at is that `app.scss`
  // is doing several components' work. A second split is not the answer next time.
  styleUrls: ['./app.scss', './app-discovery.scss'],
  templateUrl: './app.html',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly i18n = inject(TranslationService);
  protected readonly languages = LANGUAGES;

  private readonly router = inject(Router);
  private readonly categoriesApi = inject(CategoriesApiService);
  private readonly venuesApi = inject(VenuesApiService);
  private readonly sanitizer = inject(DomSanitizer);

  /**
   * The screens this role can reach, from the same list the home page reads. Every route
   * existed before this and none of them were linked from anywhere, so the only way to a
   * participant's own tickets was to know the URL.
   */
  protected readonly destinations = computed(() => destinationsFor(this.auth.role()));

  /**
   * The header strip's own copy of the same list, minus Profile - that one lives in the
   * account menu behind the avatar instead, next to Sign out rather than off on its own in
   * the destinations row. The home page still reads the unfiltered list above.
   */
  protected readonly headerDestinations = computed(() =>
    this.destinations().filter((destination) => destination.path !== '/profile'),
  );

  /**
   * ADR-0208: the ten the product ships read in the chosen language, and anything an Admin
   * typed reads exactly as typed. Without this the discovery panel is a grid of ten English
   * words under a fully translated header, which is the outcome the decision exists to avoid.
   */
  protected readonly categoryLabel = (category: Category) => categoryLabel(this.i18n, category);

  protected readonly roleLabel = computed(() => {
    const role = this.auth.role();
    return role ? this.i18n.t(`role.${role}`) : '';
  });

  protected readonly userInitial = computed(() => {
    const name = this.auth.currentUser()?.name.trim() ?? '';
    return name ? name.charAt(0).toUpperCase() : '?';
  });

  // Both endpoints require an authenticated caller, so these only load once somebody is
  // signed in - fetching them on an anonymous sign-in screen would just be a 401 nobody
  // asked for. The header's own search bar is what makes the event list and its filters
  // reachable from anywhere, not only from the events screen itself.
  protected readonly categories = signal<Category[]>([]);
  protected readonly cities = signal<string[]>([]);

  protected readonly searchTerm = signal('');
  protected readonly selectedCategoryId = signal('');
  protected readonly selectedCity = signal('');

  // Cosmetic for now - nothing downstream reads it yet, since the events query has no date
  // parameter to send it to. The row exists so the panel already has its "Ne Zaman?" shape;
  // wiring it to an actual filter is separate work once that parameter exists.
  protected readonly dateFilterOptions = ['today', 'weekend', 'thisWeek', 'thisMonth'] as const;
  protected readonly selectedDateFilter = signal<string>('');

  protected readonly languageMenuOpen = signal(false);
  protected readonly accountMenuOpen = signal(false);
  protected readonly discoveryPanelOpen = signal(false);

  protected readonly currentLanguage = computed(
    () => this.languages.find((language) => language.code === this.i18n.language()) ?? this.languages[0],
  );

  constructor() {
    let loadedForUserId: string | null = null;

    effect(() => {
      const userId = this.auth.currentUser()?.id ?? null;
      if (userId === null || userId === loadedForUserId) {
        return;
      }

      loadedForUserId = userId;

      this.categoriesApi.list().subscribe({
        next: (categories) => this.categories.set(categories),
        error: () => this.categories.set([]),
      });

      this.venuesApi.list().subscribe({
        next: (result) =>
          this.cities.set([...new Set(result.items.map((venue) => venue.city))].sort()),
        error: () => this.cities.set([]),
      });
    });
  }

  protected submitSearch(): void {
    const queryParams: Record<string, string> = {};

    if (this.searchTerm().trim()) {
      queryParams['search'] = this.searchTerm().trim();
    }
    if (this.selectedCategoryId()) {
      queryParams['categoryId'] = this.selectedCategoryId();
    }
    if (this.selectedCity()) {
      queryParams['city'] = this.selectedCity();
    }

    this.router.navigate(['/events'], { queryParams });
  }

  protected toggleLanguageMenu(): void {
    this.languageMenuOpen.update((open) => !open);
  }

  protected chooseLanguage(code: Language): void {
    this.i18n.setLanguage(code);
    this.languageMenuOpen.set(false);
  }

  protected toggleAccountMenu(): void {
    this.accountMenuOpen.update((open) => !open);
  }

  protected toggleDiscoveryPanel(): void {
    this.discoveryPanelOpen.update((open) => !open);
  }

  /**
   * A category has a name, not an icon - organizers type whatever they like, so this
   * matches on a handful of common words and falls back to one generic mark rather than
   * pretending to recognise every category anyone could ever type.
   */
  /**
   * Keyed on the slug where there is one, so renaming a shipped category - or translating its
   * label - cannot silently drop its icon (ADR-0208). Falls back to the name for an
   * Admin-added category, which is the only kind without a slug.
   *
   * Checked against all ten: the slug and the lower-cased name match the same keyword for
   * every one of them, so no icon moves today. It is the rename this protects against.
   */
  protected categoryIcon(category: { name: string; slug: string | null }): SafeHtml {
    const key = (category.slug ?? category.name).toLowerCase();
    const match = CATEGORY_ICONS.find(([keyword]) => key.includes(keyword));
    return this.sanitizer.bypassSecurityTrustHtml((match ?? CATEGORY_ICONS.at(-1)!)[1]);
  }

  protected signOut(): void {
    this.accountMenuOpen.set(false);
    this.auth.signOut();
    this.router.navigateByUrl('/');
  }
}
