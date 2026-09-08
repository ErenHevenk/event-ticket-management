/**
 * Everything the simulated payment decides, as pure functions.
 *
 * **The card number never leaves the browser** (ADR-0020 §6). There is no payment provider and
 * no merchant account, so the outcome is chosen here, from well-known test numbers, and only
 * the *result* is ever acted on. Nothing in this file is sent anywhere: no PAN, no expiry, no
 * CVV, not to the API, not to a log, not to the assist.
 *
 * Pure functions rather than a service so the checkout screen, its tests, and anything that
 * later wants to validate a card get the same answer - the same reason `Domain/Rules` exists
 * on the backend.
 */

/** What a card number is worth at the simulated till. */
export type PaymentOutcome = 'approved' | 'declined' | 'expiredCard' | 'providerError';

/**
 * The four numbers ADR-0020 §6 fixes, digits only.
 *
 * These are the industry's well-known test PANs, not anybody's card - `4242...` in particular
 * is the one every payment provider's documentation opens with. They are here so the failure
 * paths can be rehearsed the way `tools/ai-stub.mjs` makes the assist's rehearsable, rather
 * than being reachable only by breaking something on purpose.
 */
const OUTCOME_BY_NUMBER: ReadonlyMap<string, PaymentOutcome> = new Map([
  ['4242424242424242', 'approved'],
  ['4000000000000002', 'declined'],
  ['4000000000000069', 'expiredCard'],
  ['4000000000000119', 'providerError'],
]);

/** Every outcome a test number can produce, in the order the help panel lists them. */
export const TEST_CARDS: readonly { number: string; outcome: PaymentOutcome }[] = [
  ...OUTCOME_BY_NUMBER,
].map(([number, outcome]) => ({ number, outcome }));

const MAX_PAN_DIGITS = 19;
const MIN_PAN_DIGITS = 12;

/** Everything that is not a digit, removed. What every function below actually works on. */
export function digitsOnly(value: string): string {
  return value.replace(/\D/g, '');
}

/**
 * The number as it should appear in the field: groups of four, spaces between.
 *
 * Grouping is not decoration - a sixteen-digit run is genuinely hard to check against a card,
 * and this is the one part of the form a participant reads back character by character.
 */
export function formatCardNumber(value: string): string {
  return (digitsOnly(value).slice(0, MAX_PAN_DIGITS).match(/.{1,4}/g) ?? []).join(' ');
}

/**
 * The Luhn checksum. Catches a single mistyped digit and most transpositions, which is what it
 * exists for - it says nothing about whether a card exists, and is not a substitute for the
 * outcome table above.
 */
export function passesLuhn(value: string): boolean {
  const digits = digitsOnly(value);

  if (digits.length < MIN_PAN_DIGITS) {
    return false;
  }

  let sum = 0;
  let double = false;

  // Right to left: every second digit is doubled, and a doubled digit over nine has 9 taken
  // off it, which is the same as summing its two digits.
  for (let i = digits.length - 1; i >= 0; i--) {
    let digit = digits.charCodeAt(i) - 48;

    if (double) {
      digit *= 2;
      if (digit > 9) {
        digit -= 9;
      }
    }

    sum += digit;
    double = !double;
  }

  return sum % 10 === 0;
}

/**
 * Whether `MM/YY` is a real month that has not already passed.
 *
 * `now` is passed in rather than read from the clock so a test can sit on the boundary without
 * being a different test in December. The card is good through the *end* of its month, which is
 * what "valid thru" on a real card means and is a month off if you get it wrong.
 */
export function isExpiryValid(expiry: string, now: Date): boolean {
  const match = /^(\d{2})\s*\/?\s*(\d{2})$/.exec(expiry.trim());

  if (!match) {
    return false;
  }

  const month = Number(match[1]);
  const year = 2000 + Number(match[2]);

  if (month < 1 || month > 12) {
    return false;
  }

  // The first instant of the following month; anything before it is still in date.
  const expiresAt = new Date(year, month, 1);

  return now < expiresAt;
}

/** `MM/YY` as it should appear while it is being typed. */
export function formatExpiry(value: string): string {
  const digits = digitsOnly(value).slice(0, 4);

  return digits.length <= 2 ? digits : `${digits.slice(0, 2)}/${digits.slice(2)}`;
}

/** Three or four digits, and nothing else. */
export function isCvvValid(cvv: string): boolean {
  return /^\d{3,4}$/.test(cvv.trim());
}

/**
 * What the simulated till answers.
 *
 * **An unrecognised number is approved.** The alternative - refusing anything not in the table -
 * would make the happy path reachable only by pasting one exact string, and a demo where the
 * ordinary case needs a cheat sheet teaches the wrong thing. The four known numbers exist to
 * reach the *failures* deliberately; everything else that passes Luhn is a card that works.
 */
export function outcomeFor(cardNumber: string): PaymentOutcome {
  return OUTCOME_BY_NUMBER.get(digitsOnly(cardNumber)) ?? 'approved';
}

/**
 * The last four digits, for showing what was paid with once the form is gone.
 *
 * The only part of a card number this application ever keeps hold of, and it is kept in the
 * browser for the length of one screen. Same masking shape as the attendee ID number, for the
 * same reason: a fixed-length prefix says nothing about the original.
 */
export function maskCardNumber(cardNumber: string): string {
  const digits = digitsOnly(cardNumber);

  return digits.length <= 4 ? '•'.repeat(digits.length) : `•••• ${digits.slice(-4)}`;
}
