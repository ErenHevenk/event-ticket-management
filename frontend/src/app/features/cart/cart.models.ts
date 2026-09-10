import { AttendeeField } from '../events/events.models';

/**
 * One line of the participant's cart.
 *
 * The money comes from the server and is never computed here. `lineTotal` is `unitPrice`
 * times `quantity` as the API worked it out, and adding the lines up in the browser would
 * disagree with `Cart.totalPrice` the first time a price changed between two calls - and the
 * figure on screen is the one the participant argues with.
 *
 * A line holds neither a seat nor a price (ADR-0020 §4). `unitPrice` is what the event costs
 * *now*, re-read on every call, so a line that has sat in the cart can quote a different
 * number than it did yesterday. The price is fixed at checkout, not here.
 */
export interface CartLine {
  eventId: string;
  eventTitle: string;
  categoryName: string;

  /** The machine key, or null for an Admin-added category (ADR-0208). */
  categorySlug: string | null;
  venueName: string;
  venueCity: string;
  eventStartDate: string;
  eventEndDate: string;
  eventStatus: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;

  /**
   * What this line's event collects for every attendee - the same set
   * `EventDetail.requiredAttendeeFields` carries, never empty (the two names are always in it).
   *
   * The checkout screen draws its forms from this rather than fetching each event again, so
   * the forms and the lines they belong to come from one answer and cannot disagree
   * (ADR-0508). Like `unitPrice`, it is what the event asks for *now* - a cart line holds no
   * more of a claim on a field selection than it does on a seat.
   */
  requiredAttendeeFields: AttendeeField[];

  updatedDate: string;
}

/**
 * The whole cart. Every cart call answers with this, not with the line it touched, so a
 * screen never has to reassemble the rest of the cart from one changed line.
 *
 * `totalQuantity` is tickets rather than lines: three lines of two is six.
 */
export interface Cart {
  lines: CartLine[];
  totalQuantity: number;
  totalPrice: number;
}

export interface AddToCartRequest {
  eventId: string;
  quantity: number;
}

export interface SetCartQuantityRequest {
  quantity: number;
}

/** Matches `CartRules` on the server. The stepper stops here; the API refuses past it. */
export const MAX_QUANTITY_PER_LINE = 10;
