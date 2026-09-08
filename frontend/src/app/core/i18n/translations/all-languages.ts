import { Language } from '../languages';
import de from './de';
import en from './en';
import fr from './fr';
import it from './it';
import ru from './ru';
import tr from './tr';

/**
 * Every language's dictionary, imported eagerly. Production code should not import this - it is
 * exactly the eager, all-six-languages-in-one-bundle shape #133 split `translations.ts` apart to
 * get away from. `translation.service.ts` imports English eagerly and the rest through a lazy
 * `import()`; nothing at runtime needs all six loaded at once.
 *
 * This exists for the specs that do need all six at once, to check coverage rather than to
 * render anything: `computed-label-keys.spec.ts` and `event-status-labels.spec.ts` walk every
 * language for a vocabulary built by an expression (`'eventStatus.' + status` and friends) to
 * catch a label that arrived in English and nowhere else. A test bundle does not ship, so eager
 * loading here costs nothing.
 */
export const ALL_TRANSLATIONS: Record<Language, Record<string, string>> = {
  en,
  tr,
  de,
  ru,
  it,
  fr,
};
