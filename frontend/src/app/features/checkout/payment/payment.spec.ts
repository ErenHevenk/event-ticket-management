import { describe, expect, it } from 'vitest';
import {
  digitsOnly,
  formatCardNumber,
  formatExpiry,
  isCvvValid,
  isExpiryValid,
  maskCardNumber,
  outcomeFor,
  passesLuhn,
  TEST_CARDS,
} from './payment';

describe('payment', () => {
  describe('formatCardNumber', () => {
    it('groups in fours as it is typed', () => {
      expect(formatCardNumber('4242')).toBe('4242');
      expect(formatCardNumber('42424')).toBe('4242 4');
      expect(formatCardNumber('4242424242424242')).toBe('4242 4242 4242 4242');
    });

    it('ignores anything that is not a digit, including what it just inserted', () => {
      // Re-formatting its own output has to be a no-op, or every keystroke after the fourth
      // shifts the spaces along.
      expect(formatCardNumber('4242 4242 4242 4242')).toBe('4242 4242 4242 4242');
      expect(formatCardNumber('4242-4242abc')).toBe('4242 4242');
    });

    it('stops at nineteen digits', () => {
      expect(digitsOnly(formatCardNumber('4'.repeat(25)))).toHaveLength(19);
    });
  });

  describe('passesLuhn', () => {
    it.each(TEST_CARDS.map((card) => card.number))('accepts the test number %s', (number) => {
      expect(passesLuhn(number)).toBe(true);
    });

    it('rejects a single mistyped digit', () => {
      // 4242... with one digit changed - the case the checksum exists for.
      expect(passesLuhn('4242424242424243')).toBe(false);
    });

    it('rejects a transposition', () => {
      expect(passesLuhn('4000000000000092')).toBe(false);
    });

    it('rejects anything too short to be a card, including empty', () => {
      expect(passesLuhn('')).toBe(false);
      expect(passesLuhn('4242')).toBe(false);
    });

    it('reads through the grouping spaces', () => {
      expect(passesLuhn('4242 4242 4242 4242')).toBe(true);
    });
  });

  describe('isExpiryValid', () => {
    const now = new Date(2026, 8, 7); // September 2026

    it('accepts a month still to come', () => {
      expect(isExpiryValid('12/26', now)).toBe(true);
      expect(isExpiryValid('01/30', now)).toBe(true);
    });

    it('accepts the current month, because a card is good to the end of it', () => {
      // The boundary, and a month off in either direction is a real bug: 09/26 is a card that
      // still works on 7 September 2026.
      expect(isExpiryValid('09/26', now)).toBe(true);
    });

    it('refuses the month just gone', () => {
      expect(isExpiryValid('08/26', now)).toBe(false);
    });

    it('refuses a month that does not exist', () => {
      expect(isExpiryValid('00/30', now)).toBe(false);
      expect(isExpiryValid('13/30', now)).toBe(false);
    });

    it('refuses anything that is not MM/YY', () => {
      expect(isExpiryValid('', now)).toBe(false);
      expect(isExpiryValid('9/26', now)).toBe(false);
      expect(isExpiryValid('09/2026', now)).toBe(false);
    });
  });

  describe('formatExpiry', () => {
    it('inserts the slash after the month', () => {
      expect(formatExpiry('0')).toBe('0');
      expect(formatExpiry('09')).toBe('09');
      expect(formatExpiry('092')).toBe('09/2');
      expect(formatExpiry('0926')).toBe('09/26');
    });

    it('is a no-op on its own output', () => {
      expect(formatExpiry('09/26')).toBe('09/26');
    });
  });

  describe('isCvvValid', () => {
    it('takes three or four digits', () => {
      expect(isCvvValid('123')).toBe(true);
      expect(isCvvValid('1234')).toBe(true);
    });

    it('refuses anything else', () => {
      expect(isCvvValid('12')).toBe(false);
      expect(isCvvValid('12345')).toBe(false);
      expect(isCvvValid('12a')).toBe(false);
      expect(isCvvValid('')).toBe(false);
    });
  });

  describe('outcomeFor', () => {
    it.each(TEST_CARDS)('$number is $outcome', ({ number, outcome }) => {
      expect(outcomeFor(number)).toBe(outcome);
    });

    it('reads through the grouping spaces', () => {
      expect(outcomeFor('4000 0000 0000 0002')).toBe('declined');
    });

    it('approves a number it does not recognise', () => {
      // Deliberate, and the opposite of what a real gateway does - see the doc comment. The
      // happy path must not need a cheat sheet.
      expect(outcomeFor('4111111111111111')).toBe('approved');
    });

    it('gives each test number a distinct outcome', () => {
      const outcomes = new Set(TEST_CARDS.map((card) => card.outcome));

      expect(outcomes.size).toBe(TEST_CARDS.length);
    });
  });

  describe('maskCardNumber', () => {
    it('keeps only the last four', () => {
      expect(maskCardNumber('4242 4242 4242 4242')).toBe('•••• 4242');
    });

    it('never reveals a short number by showing all of it', () => {
      expect(maskCardNumber('42')).toBe('••');
    });
  });
});
