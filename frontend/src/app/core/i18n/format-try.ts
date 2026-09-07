import { Language } from './languages';

/** Locales the six-language switcher already offers, for TRY grouping and decimals. */
const LOCALES: Record<Language, string> = {
  en: 'en-GB',
  tr: 'tr-TR',
  de: 'de-DE',
  ru: 'ru-RU',
  it: 'it-IT',
  fr: 'fr-FR',
};

/**
 * One currency, no column (ADR-0020 §2). The number follows the chosen language;
 * the lira sign sits after it so `1.234,50 ₺` and `1,234.50 ₺` are both themselves.
 */
export function formatTry(amount: number, language: Language): string {
  const formatted = new Intl.NumberFormat(LOCALES[language], {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount);

  return `${formatted} ₺`;
}
