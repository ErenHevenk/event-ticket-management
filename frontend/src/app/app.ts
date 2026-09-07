import { Component, computed, effect, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { destinationsFor } from './core/navigation/navigation';
import { ThemeService } from './core/theme/theme.service';
import { FlagIcon } from './core/i18n/flag-icon';
import { LANGUAGES, Language } from './core/i18n/languages';
import { TranslationService } from './core/i18n/translation.service';
import { CategoriesApiService } from './features/categories/categories-api.service';
import { Category } from './features/categories/categories.models';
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

  protected readonly languageMenuOpen = signal(false);
  protected readonly accountMenuOpen = signal(false);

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

  protected signOut(): void {
    this.accountMenuOpen.set(false);
    this.auth.signOut();
    this.router.navigateByUrl('/');
  }
}
