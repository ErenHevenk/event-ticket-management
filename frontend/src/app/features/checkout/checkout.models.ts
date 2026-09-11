import { AttendeeInput, TicketDetails } from '../tickets/ticket.models';

/**
 * One event's worth of an order: which event, and one attendee per ticket the line buys.
 *
 * Mirrors `CheckoutController.CheckoutLineRequest`. Unlike registration, an empty `attendees`
 * is **not** "one unattributed seat" - checkout has no old caller to be lenient towards, and
 * the server answers `400` (docs/API_CONTRACTS.md). The screen never builds one: a line always
 * carries as many attendee forms as it has seats.
 */
export interface CheckoutLineRequest {
  eventId: string;
  attendees: AttendeeInput[];
}

/** The whole order. One line per event, at most once each - a repeat is a `400`, not a merge. */
export interface CheckoutRequest {
  lines: CheckoutLineRequest[];
}

/**
 * Everything `POST /api/checkout` issued, every line's tickets in one list, sharing one
 * `purchaseId`. Same shape registration answers with, which is why it is `TicketDetails` and
 * not a type of its own.
 */
export type CheckoutResult = TicketDetails[];
