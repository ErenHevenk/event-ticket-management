import { Injectable, signal } from '@angular/core';
import { DEFAULT_LANGUAGE, Language, isLanguage } from './languages';
import { TRANSLATIONS } from './translations';

const STORAGE_KEY = 'eventticket.language';

/**
 * The active language, and the lookup every translated screen reads from. A screen stores
 * the *key* in its signals rather than the resolved text, so a message already on screen
 * re-translates itself the moment the language changes instead of staying stuck in whichever
 * language was active when it was set.
 */
@Injectable({ providedIn: 'root' })
export class TranslationService {
  readonly language = signal<Language>(readStoredLanguage() ?? DEFAULT_LANGUAGE);

  constructor() {
    document.documentElement.lang = this.language();
  }

  setLanguage(language: Language): void {
    this.language.set(language);
    document.documentElement.lang = language;
    writeStoredLanguage(language);
  }

  /**
   * Resolves `key` in the active language, falling back to English, then the key itself.
   * `params` fills in `{placeholders}` in the resolved string - e.g. a translation of
   * `'{venue} holds {capacity} people.'` with `{ venue: 'Main Hall', capacity: 50 }`.
   */
  t(key: string, params?: Record<string, string | number>): string {
    const language = this.language();
    const template = TRANSLATIONS[language]?.[key] ?? TRANSLATIONS.en[key] ?? key;

    if (!params) {
      return template;
    }

    return template.replace(/\{(\w+)\}/g, (match, name) =>
      name in params ? String(params[name]) : match,
    );
  }
}

function readStoredLanguage(): Language | null {
  try {
    const value = localStorage.getItem(STORAGE_KEY);
    return value && isLanguage(value) ? value : null;
  } catch {
    // Private browsing, or storage disabled outright - English is a fine default either way.
    return null;
  }
}

function writeStoredLanguage(language: Language): void {
  try {
    localStorage.setItem(STORAGE_KEY, language);
  } catch {
    // Not being able to remember the choice is not a reason to fail the change itself.
  }
}
