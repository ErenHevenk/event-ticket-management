/** Mirrors EventStatus. Enums travel as their names, so these are the wire values. */
export type EventStatus =
  | 'Draft'
  | 'Published'
  | 'RegistrationClosed'
  | 'Completed'
  | 'Cancelled';

/** Mirrors EventListItemDto - one row of a list. */
export interface EventListItem {
  id: string;
  title: string;
  categoryId: string;
  categoryName: string;
  venueId: string;
  venueName: string;
  startDate: string;
  endDate: string;
  registrationStartDate: string;
  registrationEndDate: string;
  capacity: number;
  status: EventStatus;
  imageUrl: string | null;
}

/** Mirrors EventDetailDto. */
export interface EventDetail extends EventListItem {
  description: string | null;
  organizerId: string;
  organizerName: string;
  venueAddress: string;
  venueCapacity: number;
  createdDate: string;
}

/** Mirrors CreateEventRequest and UpdateEventRequest, which have the same shape. */
export interface EventWriteRequest {
  venueId: string;
  categoryId: string;
  title: string;
  description: string | null;
  imageUrl: string | null;
  startDate: string;
  endDate: string;
  registrationStartDate: string;
  registrationEndDate: string;
  capacity: number;
}

export interface PublicEventFilters {
  search?: string | null;
  categoryId?: string | null;
  venueId?: string | null;
  status?: EventStatus | null;
  startingFrom?: string | null;
  startingBefore?: string | null;
  page?: number;
  pageSize?: number;
}

export const MAX_TITLE_LENGTH = 250;
export const MAX_DESCRIPTION_LENGTH = 8000;

/**
 * The lifecycle, as the API allows it. Kept beside the models so a screen can ask what a
 * given event may do next instead of hard-coding a button that answers 409.
 *
 * This mirrors EventRules.CanTransitionTo. The server decides; this only decides which
 * buttons are worth showing.
 */
const TRANSITIONS: Record<EventStatus, EventStatus[]> = {
  Draft: ['Published', 'Cancelled'],
  Published: ['RegistrationClosed', 'Completed', 'Cancelled'],
  RegistrationClosed: ['Completed', 'Cancelled'],
  Completed: [],
  Cancelled: [],
};

export function allowedTransitions(status: EventStatus): EventStatus[] {
  return TRANSITIONS[status];
}

/** Mirrors EventRules.IsEditable: a finished or called-off event is not rewritten. */
export function isEditable(status: EventStatus): boolean {
  return status === 'Draft' || status === 'Published' || status === 'RegistrationClosed';
}

/** Mirrors EventRules.HoldsTheVenue - what counts as occupying a room. */
export function holdsTheVenue(status: EventStatus): boolean {
  return status !== 'Draft' && status !== 'Cancelled';
}

/**
 * Mirrors EventRules.Overlaps: each range is half-open, so a workshop ending at 12:00 and a
 * talk starting at 12:00 do not collide. Used only for the warning shown while the form is
 * being filled in - the refusal itself comes from the API.
 */
export function overlaps(
  startA: string,
  endA: string,
  startB: string,
  endB: string,
): boolean {
  return (
    new Date(startA).getTime() < new Date(endB).getTime() &&
    new Date(startB).getTime() < new Date(endA).getTime()
  );
}

/** Mirrors EventReportRowDto - one event on the organizer report. */
export interface EventReportRow {
  eventId: string;
  title: string;
  status: EventStatus;
  startDate: string;
  capacity: number;
  seatsTaken: number;
  checkedIn: number;
  cancelledTickets: number;
  fillRate: number;
  turnoutRate: number;
  feedbackCount: number;
  averageRating: number;
}

/** Mirrors OrganizerReportTotalsDto - the whole filtered set added up. */
export interface OrganizerReportTotals {
  eventCount: number;
  capacity: number;
  seatsTaken: number;
  checkedIn: number;
  cancelledTickets: number;
  fillRate: number;
  turnoutRate: number;
  feedbackCount: number;
  averageRating: number;
}

/**
 * Mirrors OrganizerReportDto. Not a PagedResult<EventReportRow>: it carries totals for every
 * event the filters matched, which is a different set from the page in `items` (ADR-0205).
 */
export interface OrganizerReport {
  items: EventReportRow[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPrevious: boolean;
  hasNext: boolean;
  totals: OrganizerReportTotals;
}
