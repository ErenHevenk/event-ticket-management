import { Language } from './languages';
import type { Dictionary } from './dictionary';
import en from './translations.en';
import tr from './translations.tr';
import de from './translations.de';
import ru from './translations.ru';
import it from './translations.it';
import fr from './translations.fr';

/**
 * All six languages, assembled eagerly - for tests that check every language answers a given
 * key (`computed-label-keys.spec.ts` and its siblings), not for the running app.
 *
 * `TranslationService` never imports this: it loads one language's `Dictionary` at a time,
 * from `translations.{code}.ts` directly, so the five languages nobody has chosen never reach
 * the initial bundle (#133). Importing this file instead would defeat that for whichever
 * screen did it, which is why nothing under `app/` outside `core/i18n`'s own tests reaches it.
 */
export const TRANSLATIONS: Record<Language, Dictionary> = { en, tr, de, ru, it, fr };
