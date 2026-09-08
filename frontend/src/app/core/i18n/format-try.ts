import { Language } from './languages';
import { LOCALE_FOR_LANGUAGE } from './locales';

/**
 * One currency, no column (ADR-0020 §2). The number follows the chosen language;
 * the lira sign sits after it so `1.234,50 ₺` and `1,234.50 ₺` are both themselves.
 */
export function formatTry(amount: number, language: Language): string {
  const formatted = new Intl.NumberFormat(LOCALE_FOR_LANGUAGE[language], {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount);

  return `${formatted} ₺`;
}
