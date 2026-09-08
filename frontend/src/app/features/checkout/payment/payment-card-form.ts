import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { TranslationService } from '../../../core/i18n/translation.service';
import {
  formatCardNumber,
  formatExpiry,
  isCvvValid,
  isExpiryValid,
  maskCardNumber,
  outcomeFor,
  passesLuhn,
  PaymentOutcome,
  TEST_CARDS,
} from './payment';

/** What the form hands back once a card has been presented. Never the card itself. */
export interface PaymentResult {
  outcome: PaymentOutcome;

  /** Last four digits only, for the receipt line. See `maskCardNumber`. */
  maskedCardNumber: string;
}

/**
 * The card form for the simulated checkout.
 *
 * **Nothing typed here leaves the browser** (ADR-0020 §6). The outcome is decided locally from
 * the well-known test numbers and only `PaymentResult` - an outcome and four digits - is emitted
 * to the host screen. There is no request from this component at all, which is the strongest
 * form the rule can take: a PAN cannot be logged, stored or audited by a component that never
 * has anywhere to send one.
 *
 * The form is a real one - grouping, an `MM/YY` mask, Luhn, a CVV - because ADR-0020 says a
 * checkout that does not look like one demonstrates nothing. The **simulation notice is not
 * optional decoration**: a form that asks for a card number without saying it is fake is the
 * one thing this screen must never be mistaken for.
 *
 * Deliberately not a `ReactiveFormsModule` form. Three fields with interdependent formatting,
 * each rewritten on every keystroke, is the case where `[(ngModel)]`-free signals and explicit
 * input handlers read better than a `FormGroup` plus three custom validators - and it keeps the
 * validation in `payment.ts`, where it is testable without a component at all.
 */
@Component({
  selector: 'app-payment-card-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './payment-card-form.html',
  styleUrl: './payment-card-form.scss',
})
export class PaymentCardForm {
  /** What the order comes to, already formatted by the host - this component does no maths. */
  readonly formattedTotal = input.required<string>();

  /** Disables the whole form while the host is placing the order. */
  readonly busy = input(false);

  /** An outcome and a masked number. Never a card. */
  readonly paid = output<PaymentResult>();

  /** The participant backed out. The host decides what that means. */
  readonly cancelled = output<void>();

  protected readonly i18n = inject(TranslationService);
  protected readonly testCards = TEST_CARDS;

  protected readonly cardNumber = signal('');
  protected readonly cardholder = signal('');
  protected readonly expiry = signal('');
  protected readonly cvv = signal('');

  /** Errors appear once the participant has tried to submit, not while they are still typing. */
  protected readonly submitted = signal(false);
  protected readonly showTestCards = signal(false);

  protected readonly cardNumberError = computed(() =>
    passesLuhn(this.cardNumber()) ? null : 'checkout.payment.error.cardNumber',
  );

  protected readonly cardholderError = computed(() =>
    this.cardholder().trim().length > 0 ? null : 'checkout.payment.error.cardholder',
  );

  // `new Date()` is read here rather than injected because this is the browser's own clock
  // deciding whether a card the participant is holding has expired - there is no server
  // authority to disagree with, and nothing downstream depends on the value.
  protected readonly expiryError = computed(() =>
    isExpiryValid(this.expiry(), new Date()) ? null : 'checkout.payment.error.expiry',
  );

  protected readonly cvvError = computed(() =>
    isCvvValid(this.cvv()) ? null : 'checkout.payment.error.cvv',
  );

  protected readonly isValid = computed(
    () =>
      this.cardNumberError() === null &&
      this.cardholderError() === null &&
      this.expiryError() === null &&
      this.cvvError() === null,
  );

  protected onCardNumberInput(value: string): void {
    this.cardNumber.set(formatCardNumber(value));
  }

  protected onExpiryInput(value: string): void {
    this.expiry.set(formatExpiry(value));
  }

  protected onCvvInput(value: string): void {
    this.cvv.set(value.replace(/\D/g, '').slice(0, 4));
  }

  protected onCardholderInput(value: string): void {
    this.cardholder.set(value);
  }

  protected toggleTestCards(): void {
    this.showTestCards.update((shown) => !shown);
  }

  /** Fills the form with a test number, so the failure paths are one click rather than a retype. */
  protected useTestCard(number: string): void {
    this.cardNumber.set(formatCardNumber(number));
    this.cardholder.set('Test Cardholder');
    this.expiry.set(formatExpiry('1230'));
    this.cvv.set('123');
  }

  /**
   * The native `submit` event, not `(ngSubmit)`. This component deliberately imports neither
   * forms module, and `ngSubmit` is a directive output rather than a DOM event - bound without
   * its directive it simply never fires, silently, which is a slow way to find out.
   */
  protected submit(event: Event): void {
    event.preventDefault();
    this.submitted.set(true);

    if (!this.isValid() || this.busy()) {
      return;
    }

    this.paid.emit({
      outcome: outcomeFor(this.cardNumber()),
      maskedCardNumber: maskCardNumber(this.cardNumber()),
    });
  }

  protected cancel(): void {
    this.cancelled.emit();
  }
}
