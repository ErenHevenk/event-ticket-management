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
import { categoryIconFor } from './features/categories/category-icons';
import { VenuesApiService } from './features/venues/venues-api.service';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FlagIcon],
  selector: 'app-root',
  styleUrl: './app.scss',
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
          // Turkish collation, not a bare sort: Ç and İ sit past Z in Unicode, so code-point
          // order put Çanakkale and İstanbul below Zonguldak - at the bottom of the panel.
          // The same one-line fix the /events filter needed, and here so the two agree
          // (ADR-0210). The values themselves are canonical already: venues.city is a
          // foreign key into the 81 now.
          this.cities.set(
            [...new Set(result.items.map((venue) => venue.city))].sort((a, b) =>
              a.localeCompare(b, 'tr'),
            ),
          ),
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
    // Not awaited: the menu closes immediately, and the screen re-renders on its own once the
    // chunk arrives, the same way any other translated screen picks up a language switch.
    void this.i18n.setLanguage(code);
    this.languageMenuOpen.set(false);
  }

  protected toggleAccountMenu(): void {
    this.accountMenuOpen.update((open) => !open);
  }

  protected toggleDiscoveryPanel(): void {
    this.discoveryPanelOpen.update((open) => !open);
  }

  /**
   * The panel's tile icon. The lookup and its keyword list live in `category-icons.ts`, where
   * a spec can reach them; this is only the trust boundary around the result.
   *
   * The markup is a constant string picked from a fixed list - no part of a category's name
   * reaches it - which is what makes bypassing the sanitizer safe here.
   */
  protected categoryIcon(category: { name: string; slug: string | null }): SafeHtml {
    return this.sanitizer.bypassSecurityTrustHtml(categoryIconFor(category));
  }

  protected signOut(): void {
    this.accountMenuOpen.set(false);
    this.auth.signOut();
    this.router.navigateByUrl('/');
  }
}
