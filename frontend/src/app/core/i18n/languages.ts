/** One entry per language the language switcher offers. */
export interface LanguageOption {
  readonly code: Language;
  readonly nativeName: string;
}

export type Language = 'en' | 'tr' | 'de' | 'ru' | 'it' | 'fr';

export const DEFAULT_LANGUAGE: Language = 'en';

export const LANGUAGES: readonly LanguageOption[] = [
  { code: 'en', nativeName: 'English' },
  { code: 'tr', nativeName: 'Türkçe' },
  { code: 'de', nativeName: 'Deutsch' },
  { code: 'ru', nativeName: 'Русский' },
  { code: 'it', nativeName: 'Italiano' },
  { code: 'fr', nativeName: 'Français' },
];

export function isLanguage(value: string): value is Language {
  return LANGUAGES.some((language) => language.code === value);
}

const STORAGE_KEY = 'eventticket.language';

/**
 * The language this browser last chose, or English.
 *
 * Here rather than inside TranslationService because app.config needs the same answer before
 * any injector exists: LOCALE_ID is resolved while the application is being built, so it
 * cannot ask a service for it.
 */
export function readStoredLanguage(): Language {
  try {
    const value = localStorage.getItem(STORAGE_KEY);
    return value && isLanguage(value) ? value : DEFAULT_LANGUAGE;
  } catch {
    // Private browsing, or storage disabled outright - English is a fine default either way.
    return DEFAULT_LANGUAGE;
  }
}

export function writeStoredLanguage(language: Language): void {
  try {
    localStorage.setItem(STORAGE_KEY, language);
  } catch {
    // Not being able to remember the choice is not a reason to fail the change itself.
  }
}
