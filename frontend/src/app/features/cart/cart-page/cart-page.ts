import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { formatTry } from '../../../core/i18n/format-try';
import { TranslationService } from '../../../core/i18n/translation.service';
import { eventCategoryLabel } from '../../categories/categories.models';
import { EventStatusBadge } from '../../events/event-status-badge/event-status-badge';
import { EventStatus } from '../../events/events.models';
import { TrendingCarousel } from '../../events/trending-carousel/trending-carousel';
import { CartApiService } from '../cart-api.service';
import { Cart, CartLine, MAX_QUANTITY_PER_LINE } from '../cart.models';

/**
 * The participant's cart: what they intend to buy, what each line comes to, and what the
 * whole thing costs.
 *
 * <b>Nothing here is reserved.</b> A cart line holds no seat (ADR-0020 §4), so an event can
 * fill up or close while a line sits in this list. That is why each row carries the event's
 * status rather than only its title - the screen would otherwise show a confident order for
 * an event that cannot be bought, and the participant would find out at checkout.
 *
 * Every call answers with the whole cart, so each handler simply replaces what is held rather
 * than patching one line. Two tabs on this screen therefore converge on the next action
 * instead of drifting.
 */
@Component({
  selector: 'app-cart-page',
  imports: [DatePipe, RouterLink, EventStatusBadge, TrendingCarousel],
  templateUrl: './cart-page.html',
  styleUrl: './cart-page.scss',
})
export class CartPage {
  private readonly api = inject(CartApiService);
  protected readonly i18n = inject(TranslationService);

  protected readonly cart = signal<Cart | null>(null);
  protected readonly loadFailed = signal(false);

  /**
   * The line a request is in flight for, so its own controls disable without freezing the
   * rest of the cart. One id rather than a set: the controls of the line being changed are
   * the ones disabled, and a participant cannot click two lines at the same instant.
   */
  protected readonly busyEventId = signal<string | null>(null);

  /** A failed change, named by its line, so the note appears where the click was. */
  protected readonly failedEventId = signal<string | null>(null);

  protected readonly isEmpty = computed(() => this.cart()?.lines.length === 0);

  protected readonly maxQuantity = MAX_QUANTITY_PER_LINE;

  constructor() {
    this.api.mine().subscribe({
      next: (cart) => this.cart.set(cart),
      error: () => this.loadFailed.set(true),
    });
  }

  protected increase(line: CartLine): void {
    this.setQuantity(line, line.quantity + 1);
  }

  protected decrease(line: CartLine): void {
    this.setQuantity(line, line.quantity - 1);
  }

  protected remove(line: CartLine): void {
    this.run(line.eventId, this.api.remove(line.eventId));
  }

  /**
   * What this line's category is called, through the same rule the tile, the card and the
   * detail page use - deliberately delegating rather than deciding again (ADR-0208).
   *
   * A third copy of "translate it if it ships, show it as typed if an Admin wrote it" is how
   * the four surfaces come to disagree, which is exactly what happened here: the cart printed
   * the stored name, so the same event read "Sinema" on the tile and "Cinema" in the basket.
   */
  protected categoryLabel(line: CartLine): string {
    return eventCategoryLabel(this.i18n, line);
  }

  protected money(amount: number): string {
    return formatTry(amount, this.i18n.language());
  }

  /**
   * Free is a different answer to "what does this cost" than zero is, the same distinction
   * `eventPriceLabel` makes on the event screens - a participant should not have to read
   * `0,00 ₺` and work out that it means there is nothing to pay (ADR-0020 §3).
   *
   * It applies to all three figures, not only the unit price. A row reading "Free each" over
   * a line total of `0,00 ₺` makes the reader check whether they are being charged after all,
   * which is the doubt the rule exists to remove - and it is exactly what this screen did
   * until it was looked at in a browser.
   */
  protected priceLabel(amount: number): string {
    return amount === 0 ? this.i18n.t('event.free') : this.money(amount);
  }

  /**
   * Singular and plural as two keys picked here rather than one string with an "(s)" in it.
   * Every language in the switcher needs its own pair anyway, and several of them - Turkish
   * among them - use the same word for both, which a suffix cannot express.
   */
  protected ticketCount(quantity: number): string {
    return quantity === 1
      ? this.i18n.t('cart.totalTicketsOne')
      : this.i18n.t('cart.totalTickets', { quantity });
  }

  protected quantityLabel(line: CartLine): string {
    return line.quantity === 1
      ? this.i18n.t('cart.quantityOfOne', { title: line.eventTitle })
      : this.i18n.t('cart.quantityOf', { quantity: line.quantity, title: line.eventTitle });
  }

  /** The badge takes the typed status; the cart carries it as the string the API sent. */
  protected statusOf(line: CartLine): EventStatus {
    return line.eventStatus as EventStatus;
  }

  /**
   * Whether this line could still be bought. A cart holds no seat, so a line can outlive the
   * window that would let it be claimed, and saying so on the row is the honest place.
   */
  protected isBuyable(line: CartLine): boolean {
    return line.eventStatus === 'Published';
  }

  private setQuantity(line: CartLine, quantity: number): void {
    // The stepper never asks for zero. Zero is not a quantity the API accepts - removing is
    // its own verb - so the minus button stops at one and the row's own Remove does the rest.
    if (quantity < 1 || quantity > MAX_QUANTITY_PER_LINE) {
      return;
    }

    this.run(line.eventId, this.api.setQuantity(line.eventId, quantity));
  }

  private run(eventId: string, request: ReturnType<CartApiService['remove']>): void {
    this.busyEventId.set(eventId);
    this.failedEventId.set(null);

    request.subscribe({
      next: (cart) => {
        this.cart.set(cart);
        this.busyEventId.set(null);
      },
      error: () => {
        this.busyEventId.set(null);
        this.failedEventId.set(eventId);
      },
    });
  }
}
