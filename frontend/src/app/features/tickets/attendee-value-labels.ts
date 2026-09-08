import { Gender, Nationality } from './ticket.models';

/**
 * The Gender and Nationality wire values (Domain/Enums), in the order the registration form's
 * pickers and the ticket detail page's read-only display both use - one list per vocabulary,
 * typed once, rather than a second copy drifting out of sync with it.
 *
 * No labels here: `profile.gender.*` and `profile.nationality.*` already carry them in all six
 * languages (the profile screen's own picker reads the same keys), so a value is turned into
 * display text with `i18n.t('profile.gender.' + value)` at the point it is shown, not by a
 * second, English-only lookup living beside this one.
 */
export const GENDER_VALUES: readonly Gender[] = ['Female', 'Male', 'PreferNotToSay'];

export const NATIONALITY_VALUES: readonly Nationality[] = [
  'UnitedKingdom',
  'Turkiye',
  'Deutschland',
  'Russia',
  'Italia',
  'France',
  'Other',
];
