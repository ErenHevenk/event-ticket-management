import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { TranslationService } from '../../../core/i18n/translation.service';
import { CartApiService } from '../cart-api.service';
import { MAX_QUANTITY_PER_LINE } from '../cart.models';

/**
 * Puts one event in the participant's cart, from the event detail page.
 *
 * This is the only way into the cart, which is why it lives beside `RegisterButton` on
 * Intern 2's screen rather than on one of mine - the same arrangement that component already
 * has, and one line in their template.
 *
 * <b>Adding is not registering.</b> A cart line holds no seat (ADR-0020 §4), so this claims
 * nothing and refuses nothing that registration would refuse; the event can fill up while the
 * line sits there.
 *
 * <b>On a priced event this is the only button.</b> Registering directly issues the ticket on
 * the spot with no payment in front of it, so it is offered for a free event alone (ADR-0020
 * §3) - the two sat side by side until #159, where a participant could take the paid ticket for
 * nothing. Where both appear, they are still deliberately not merged: one takes a seat now, the
 * other says what you intend to buy.
 *
 * <b>A signed-out visitor gets a "Sign in to buy" link in place of the controls</b> (#160).
 * `EventDetail.canTakePart` renders this component for a signed-out visitor now, precisely so
 * there is something here to press - a bare event page with nothing clickable cannot send
 * anyone to sign-in and back. The link carries a `returnUrl` back to this exact event, built
 * from `eventId` rather than read from the router, so it stays correct even if this instance is
 * reused for a different event without a full navigation.
 */
@Component({
  selector: 'app-add-to-cart-button',
  imports: [RouterLink],
  templateUrl: './add-to-cart-button.html',
  styleUrl: './add-to-cart-button.scss',
})
export class AddToCartButton {
  private readonly api = inject(CartApiService);
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(TranslationService);

  readonly eventId = input.required<string>();

  protected readonly signedIn = computed(() => this.auth.isSignedIn());
  protected readonly returnUrl = computed(() => `/events/${this.eventId()}`);

  protected readonly quantity = signal(1);
  protected readonly busy = signal(false);
  protected readonly added = signal(false);

  /**
   * The refusal, in the participant's language where we have a key for it, and the server's
   * own sentence where we do not. A 409 here is a real answer - the window closed, or the
   * line would go over ten - and inventing one message for all of them would say less than
   * the server already did.
   *
   * Both of those now arrive with an `errorCode` (#191), so both read in the reader's language
   * rather than in English. The fall-through stays for a refusal that has not been given one:
   * the server's sentence says more than a generic message, even in the wrong language.
   */
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly maxQuantity = MAX_QUANTITY_PER_LINE;

  protected increase(): void {
    if (this.quantity() < MAX_QUANTITY_PER_LINE) {
      this.quantity.update((value) => value + 1);
    }
  }

  protected decrease(): void {
    if (this.quantity() > 1) {
      this.quantity.update((value) => value - 1);
    }
  }

  protected add(): void {
    // The button is disabled while a request is open, and this asks again anyway. Leaving the
    // disabled attribute as the only guard makes "an impatient double-click cannot add the
    // line twice" a fact about one template binding rather than about the component.
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.added.set(false);
    this.errorMessage.set(null);

    this.api.add(this.eventId(), this.quantity()).subscribe({
      next: () => {
        this.busy.set(false);
        this.added.set(true);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(describeAddFailure(error, this.i18n));
      },
    });
  }
}

/**
 * What a refused add says, keyed on the code rather than on the sentence.
 *
 * `REGISTRATION_NOT_OPEN` is the same code registration, checkout and the waitlist give for
 * this rule - one refusal with one spelling, whichever door it arrives through (#188, #191).
 */
const MESSAGE_KEY_BY_ERROR_CODE: Readonly<Record<string, string>> = {
  REGISTRATION_NOT_OPEN: 'cart.error.registrationClosed',
  CART_LINE_QUANTITY_EXCEEDED: 'cart.error.lineQuantity',
};

function describeAddFailure(error: unknown, i18n: TranslationService): string {
  if (error instanceof HttpErrorResponse && error.status === 429) {
    return i18n.t('cart.error.rateLimited');
  }

  const body = (error as { error?: { detail?: string; errorCode?: string; cartLineQuantity?: number } })
    ?.error;

  if (body?.errorCode === 'CART_LINE_QUANTITY_EXCEEDED') {
    // The one refusal whose wording needs numbers. The maximum is this component's own
    // constant; how many the line already holds only the server knows, so it sends it.
    return i18n.t('cart.error.lineQuantity', {
      max: MAX_QUANTITY_PER_LINE,
      held: body.cartLineQuantity ?? 0,
    });
  }

  const key = body?.errorCode ? MESSAGE_KEY_BY_ERROR_CODE[body.errorCode] : undefined;

  // A key first, then whatever the server said, then our own wording. The middle step is the
  // one that keeps an uncoded refusal informative instead of generic.
  return key ? i18n.t(key) : (body?.detail ?? i18n.t('cart.addFailed'));
}
