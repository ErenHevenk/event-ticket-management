import { EventStatus } from '../events/events.models';

/** Mirrors TicketStatus. */
export type TicketStatus = 'Active' | 'Cancelled' | 'CheckedIn';

/** Mirrors the Gender enum (Domain/Enums/Gender.cs). Wire values, not display labels. */
export type Gender = 'Female' | 'Male' | 'PreferNotToSay';

/** Mirrors the Nationality enum (Domain/Enums/Nationality.cs). Wire values, not display labels. */
export type Nationality = 'UnitedKingdom' | 'Turkiye' | 'Deutschland' | 'Russia' | 'Italia' | 'France' | 'Other';

/**
 * One attendee in a registration request - mirrors the body `POST /api/events/{id}/tickets`
 * takes (docs/API_CONTRACTS.md). Every field is optional at this layer; which ones the event
 * actually requires is `EventDetail.requiredAttendeeFields`, enforced by the form building this,
 * not by this type.
 */
export interface AttendeeInput {
  firstName: string | null;
  surname: string | null;
  dateOfBirth: string | null;
  gender: Gender | null;
  nationality: Nationality | null;
  idNumber: string | null;
}

/** Mirrors TicketListItemDto - the row shown on "my tickets". No QR image. */
export interface TicketListItem {
  id: string;
  eventId: string;
  eventTitle: string;
  eventStartDate: string;
  /** The event's cover, not the poster - a wide card per event, same choice as the event grid. */
  eventCoverImageUrl: string;
  /** Only ever used to decide whether this card offers a "leave a review" link - see the page. */
  eventStatus: EventStatus;
  ticketNumber: string;
  attendeeName: string;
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

  /**
   * The event's cover - the wide banner, not the poster (#198). The ticket stub's photo panel
   * is a fixed wide/short rectangle built to be recognised at a glance; the poster's portrait
   * artwork would crop to a thin sliver of itself in a strip that shape. Read live from the
   * event, not snapshotted, so a corrected cover reaches every outstanding ticket at once.
   * Never null - both of an event's photographs are required (ADR-0212).
   */
  eventCoverImageUrl: string;

  /** Where to go. The name is what people navigate by; the address is what they paste into a map. */
  venueName: string;
  venueAddress: string;
  venueCity: string;

  ticketNumber: string;
  attendeeName: string;
  attendeeDateOfBirth: string | null;
  attendeeGender: Gender | null;
  attendeeNationality: Nationality | null;
  /** Last four digits only, or null - see ADR-0019 §5. Never the raw ID number. */
  attendeeIdNumberMasked: string | null;
  qrCodeImage: string;
  status: TicketStatus;
  createdDate: string;

  /** What this ticket cost, snapshotted at issue time - zero for a free registration. */
  pricePaid: number;

  /** Groups this ticket with every other one bought in the same checkout. Null for a free registration. */
  purchaseId: string | null;
}
