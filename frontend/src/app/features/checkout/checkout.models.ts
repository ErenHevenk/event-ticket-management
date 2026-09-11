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

  /**
   * Which of `attendees` is the participant themselves, when one is (#155). The server fills
   * that entry's nationality and ID number from their profile where the event asks for them and
   * the entry left them empty - the only way the ID number gets there without being typed, since
   * `GET /api/auth/me` only ever answers with a mask. Null for a line nobody claimed.
   */
  selfIndex: number | null;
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
