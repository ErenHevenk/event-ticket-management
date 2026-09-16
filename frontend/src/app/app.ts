import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { destinationsFor } from './core/navigation/navigation';
import { headerOverHero } from './core/layout/header-over-hero';
import { ThemeService } from './core/theme/theme.service';
import { FlagIcon } from './core/i18n/flag-icon';
import { LANGUAGES, Language } from './core/i18n/languages';
import { TranslationService } from './core/i18n/translation.service';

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
  protected readonly headerOverHero = headerOverHero;

  private readonly router = inject(Router);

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

  protected readonly languageMenuOpen = signal(false);
  protected readonly accountMenuOpen = signal(false);

  protected readonly currentLanguage = computed(
    () => this.languages.find((language) => language.code === this.i18n.language()) ?? this.languages[0],
  );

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

  protected signOut(): void {
    this.accountMenuOpen.set(false);
    this.auth.signOut();
    this.router.navigateByUrl('/');
  }
}
