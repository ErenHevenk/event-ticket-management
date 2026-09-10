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
      error: (error: { error?: { detail?: string } }) => {
        this.busy.set(false);
        this.errorMessage.set(error?.error?.detail ?? this.i18n.t('cart.addFailed'));
      },
    });
  }
}
