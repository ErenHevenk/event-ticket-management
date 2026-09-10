import { InjectionToken, Injectable, inject, signal } from '@angular/core';
import type { Dictionary } from './dictionary';
import { Language, readStoredLanguage, writeStoredLanguage } from './languages';
import en from './translations.en';

/** One loader per non-English language - see {@link I18N_LOADERS} for why this is a token rather than a plain constant. */
export type LanguageLoaders = Record<Exclude<Language, 'en'>, () => Promise<{ default: Dictionary }>>;

/**
 * One loader per non-English language, each a dynamic `import()` so its chunk ships only to a
 * visitor who actually picks it - see #133: six languages eagerly bundled together, five of
 * them dead weight for any one visitor, crossed the 500 kB warning on a single unrelated form.
 * English stays a static import above instead of a seventh entry here: it is the fallback
 * `t()` needs before anything else has loaded, so it was never a candidate for lazy loading.
 *
 * An injection token rather than a plain module-level constant: this project's Vitest/Angular
 * harness refuses `vi.mock` on a relative import ("Please use Angular TestBed for mocking
 * dependencies"), and a chunk that fails to load - the retry behaviour `ensureLoaded` below
 * exists for - is otherwise untestable. A test overrides this token with a loader that fails
 * on purpose; production takes the default factory below, unchanged.
 */
export const I18N_LOADERS = new InjectionToken<LanguageLoaders>('I18N_LOADERS', {
  providedIn: 'root',
  factory: () => ({
    tr: () => import('./translations.tr'),
    de: () => import('./translations.de'),
    ru: () => import('./translations.ru'),
    it: () => import('./translations.it'),
    fr: () => import('./translations.fr'),
  }),
});

/**
 * The active language, and the lookup every translated screen reads from. A screen stores
 * the *key* in its signals rather than the resolved text, so a message already on screen
 * re-translates itself the moment the language changes instead of staying stuck in whichever
 * language was active when it was set.
 *
 * `t()` stays synchronous - every template calls it directly, with no `async` pipe anywhere -
 * so a language that has not loaded yet answers in English rather than making every call site
 * await one. Because `t()` reads the `dictionaries` signal below, an OnPush screen still
 * re-renders on its own the moment the real chunk arrives; nothing calling `t()` needs to know
 * loading happened at all. The one place that does is a test asserting a translation
 * immediately after `setLanguage` - `ensureLoaded` is there for exactly that, and `setLanguage`
 * returns the same promise for a caller that wants to await the switch itself.
 */
@Injectable({ providedIn: 'root' })
export class TranslationService {
  private readonly loaders = inject(I18N_LOADERS);

  readonly language = signal<Language>(readStoredLanguage());

  private readonly dictionaries = signal<Partial<Record<Language, Dictionary>>>({ en });
  private readonly loading = new Map<Language, Promise<void>>();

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
   * Resolves once `t()` can answer for `language` - immediately for English or a language
   * already loaded. Production callers may leave the promise unawaited (`setLanguage` does);
   * a test asserting a translation right after switching should await it instead of relying on
   * the chunk having already arrived.
   */
  ensureLoaded(language: Language): Promise<void> {
    if (language === 'en' || this.dictionaries()[language]) {
      return Promise.resolve();
    }

    let inFlight = this.loading.get(language);

    if (!inFlight) {
      inFlight = this.loaders[language]()
        .then((module) => {
          this.dictionaries.update((current) => ({ ...current, [language]: module.default }));
        })
        .catch((error: unknown) => {
          // A chunk that failed once - a flaky connection, or a deploy that replaced the
          // hashed filename under an open tab - must not be a permanent English screen with
          // the switcher still reading the language that failed. Dropping the map entry lets
          // the next `ensureLoaded`/`setLanguage` for this language try the import again
          // instead of returning the same rejection forever; `t()` keeps answering from the
          // English fallback in the meantime, same as while the first attempt was in flight.
          this.loading.delete(language);
          throw error;
        });
      this.loading.set(language, inFlight);
    }

    return inFlight;
  }

  /**
   * Resolves `key` in the active language, falling back to English, then the key itself. A
   * language whose chunk has not arrived yet has no entry in `dictionaries()`, so this takes
   * the same English-fallback branch a merely-untranslated key would - the two look identical
   * from here, and both correct themselves the moment the real dictionary is in.
   *
   * `params` fills in `{placeholders}` in the resolved string - e.g. a translation of
   * `'{venue} holds {capacity} people.'` with `{ venue: 'Main Hall', capacity: 50 }`.
   */
  t(key: string, params?: Record<string, string | number>): string {
    const language = this.language();
    const dict = this.dictionaries();
    const template = dict[language]?.[key] ?? dict.en?.[key] ?? key;

    if (!params) {
      return template;
    }

    return template.replace(/\{(\w+)\}/g, (match, name) =>
      name in params ? String(params[name]) : match,
    );
  }
}
