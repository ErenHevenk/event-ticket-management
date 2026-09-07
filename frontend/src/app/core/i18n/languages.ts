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
