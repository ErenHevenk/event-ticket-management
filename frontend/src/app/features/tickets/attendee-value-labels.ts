import { Gender, Nationality } from './ticket.models';

/**
 * Display labels for the Gender and Nationality wire values (Domain/Enums), shared between the
 * registration form's pickers and the ticket detail page's read-only display - one label per
 * value, typed once, rather than a second copy of the vocabulary drifting out of sync with it.
 *
 * English only, matching the rest of the tickets module today - see #83.
 */
export const GENDER_LABELS: Record<Gender, string> = {
  Female: 'Female',
  Male: 'Male',
  PreferNotToSay: 'Prefer not to say',
};

export const NATIONALITY_LABELS: Record<Nationality, string> = {
  UnitedKingdom: 'United Kingdom',
  Turkiye: 'Türkiye',
  Deutschland: 'Deutschland',
  Russia: 'Russia',
  Italia: 'Italia',
  France: 'France',
  Other: 'Other',
};

export const GENDER_OPTIONS: ReadonlyArray<{ value: Gender; label: string }> = (
  Object.entries(GENDER_LABELS) as [Gender, string][]
).map(([value, label]) => ({ value, label }));

export const NATIONALITY_OPTIONS: ReadonlyArray<{ value: Nationality; label: string }> = (
  Object.entries(NATIONALITY_LABELS) as [Nationality, string][]
).map(([value, label]) => ({ value, label }));
