import { Injectable, PendingTasks, inject, signal } from '@angular/core';
import { DEFAULT_LANGUAGE, Language, isLanguage } from './languages';
import en from './translations/en';

const STORAGE_KEY = 'eventticket.language';

/**
 * Loads a language's dictionary on demand. English is not here - it is the fallback and the
 * default, so `TranslationService` imports it eagerly instead of through this table, and it
 * never leaves the initial bundle. Everything else does, one `import()` per language, the first
 * time that language is actually chosen (#133 - all six used to ship eagerly and the bundle
 * crossed the 500kB warning over it).
 */
const LANGUAGE_LOADERS: Record<Exclude<Language, 'en'>, () => Promise<Record<string, string>>> = {
  tr: () => import('./translations/tr').then((m) => m.default),
  de: () => import('./translations/de').then((m) => m.default),
  ru: () => import('./translations/ru').then((m) => m.default),
  it: () => import('./translations/it').then((m) => m.default),
  fr: () => import('./translations/fr').then((m) => m.default),
};

/**
 * The active language, and the lookup every translated screen reads from. A screen stores
 * the *key* in its signals rather than the resolved text, so a message already on screen
 * re-translates itself the moment the language changes instead of staying stuck in whichever
 * language was active when it was set.
 *
 * Only English is loaded up front. Choosing another language kicks off a dynamic import for its
 * dictionary; until that resolves, `t()` reads through to the English text for any key the
 * chosen language does not have loaded yet - the same fallback it already had for a key a
 * language genuinely has not translated, so a switch never shows a blank or a raw key, just
 * English for a moment. The import is wrapped in Angular's `PendingTasks`, so anything awaiting
 * `ApplicationRef.isStable` (`fixture.whenStable()`, for instance) waits for the real
 * translation to land rather than racing it; `setLanguage` also returns that same promise
 * directly, for a caller with no fixture to wait on instead.
 */
@Injectable({ providedIn: 'root' })
export class TranslationService {
  private readonly pendingTasks = inject(PendingTasks);

  private readonly dictionaries = signal<Partial<Record<Language, Record<string, string>>>>({
    en,
  });
  private readonly loads = new Map<Language, Promise<void>>();

  readonly language = signal<Language>(readStoredLanguage() ?? DEFAULT_LANGUAGE);

  constructor() {
    document.documentElement.lang = this.language();
    void this.ensureLoaded(this.language());
  }

  setLanguage(language: Language): Promise<void> {
    this.language.set(language);
    document.documentElement.lang = language;
    writeStoredLanguage(language);
    return this.ensureLoaded(language);
  }

  /**
   * Resolves `key` in the active language, falling back to English, then the key itself.
   * `params` fills in `{placeholders}` in the resolved string - e.g. a translation of
   * `'{venue} holds {capacity} people.'` with `{ venue: 'Main Hall', capacity: 50 }`.
   */
  t(key: string, params?: Record<string, string | number>): string {
    const language = this.language();
    const dictionaries = this.dictionaries();
    const template = dictionaries[language]?.[key] ?? dictionaries.en![key] ?? key;

    if (!params) {
      return template;
    }

    return template.replace(/\{(\w+)\}/g, (match, name) =>
      name in params ? String(params[name]) : match,
    );
  }

  private ensureLoaded(language: Language): Promise<void> {
    if (language === 'en') {
      return Promise.resolve();
    }

    const inFlight = this.loads.get(language);
    if (inFlight) {
      return inFlight;
    }

    // `PendingTasks.run()` itself returns void (still developer-preview as of this Angular
    // version) - it is here only so `ApplicationRef.isStable` / `fixture.whenStable()` block on
    // the same work `load` already tracks, not as the promise we hand back below.
    const load = (async () => {
      const dictionary = await LANGUAGE_LOADERS[language]();
      this.dictionaries.update((current) => ({ ...current, [language]: dictionary }));
    })();

    this.loads.set(language, load);
    this.pendingTasks.run(() => load);
    return load;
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
