/** Mirrors TicketStatus. */
export type TicketStatus = 'Active' | 'Cancelled' | 'CheckedIn';

/** Mirrors TicketListItemDto - the row shown on "my tickets". No QR image. */
export interface TicketListItem {
  id: string;
  eventId: string;
  eventTitle: string;
  eventStartDate: string;
  ticketNumber: string;
  status: TicketStatus;
  createdDate: string;
}

/** Mirrors TicketDetailsDto - one ticket in full, including the QR image the door scans. */
export interface TicketDetails {
  id: string;
  eventId: string;
  eventTitle: string;
  eventStartDate: string;
  eventCategory: string;

  /**
   * The slug of the event's category, or null for one an Admin typed. The reveal scene keys
   * on this rather than on the name, which is translated on screen (ADR-0208).
   */
  eventCategorySlug: string | null;

  /** Where to go. The name is what people navigate by; the address is what they paste into a map. */
  venueName: string;
  venueAddress: string;
  venueCity: string;

  ticketNumber: string;
  attendeeName: string;
  qrCodeImage: string;
  status: TicketStatus;
  createdDate: string;
}
