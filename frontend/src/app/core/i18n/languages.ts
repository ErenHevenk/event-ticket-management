/** One entry per language the language switcher offers. */
export interface LanguageOption {
  readonly code: Language;
  readonly nativeName: string;
  /** A flag emoji, shown in a small round badge next to the name. */
  readonly flag: string;
}

export type Language = 'en' | 'tr' | 'de' | 'ru' | 'it';

export const DEFAULT_LANGUAGE: Language = 'en';

export const LANGUAGES: readonly LanguageOption[] = [
  { code: 'en', nativeName: 'English', flag: '🇬🇧' },
  { code: 'tr', nativeName: 'Türkçe', flag: '🇹🇷' },
  { code: 'de', nativeName: 'Deutsch', flag: '🇩🇪' },
  { code: 'ru', nativeName: 'Русский', flag: '🇷🇺' },
  { code: 'it', nativeName: 'Italiano', flag: '🇮🇹' },
];

export function isLanguage(value: string): value is Language {
  return LANGUAGES.some((language) => language.code === value);
}
