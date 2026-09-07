import { describe, expect, it } from 'vitest';
import { formatTry } from './format-try';

describe('formatTry', () => {
  it('puts the lira sign after the number, with English grouping', () => {
    expect(formatTry(1234.5, 'en')).toBe('1,234.50 ₺');
    expect(formatTry(0, 'en')).toBe('0.00 ₺');
  });

  it('uses a comma for decimals when the language does', () => {
    expect(formatTry(1234.5, 'tr')).toBe('1.234,50 ₺');
    expect(formatTry(0, 'tr')).toBe('0,00 ₺');
    expect(formatTry(1234.5, 'de')).toBe('1.234,50 ₺');
  });
});
