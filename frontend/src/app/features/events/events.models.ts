/** Mirrors EventStatus. Enums travel as their names, so these are the wire values. */
export type EventStatus =
  | 'Draft'
  | 'PendingApproval'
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

  /**
   * Why an Admin sent it back, or null. Only ever set on a rejected, not-yet-resubmitted
   * Draft. On the list because the organizer grid is where they decide what to do next.
   */
  rejectionReason: string | null;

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
  city?: string | null;
  status?: EventStatus | null;
  startingFrom?: string | null;
  startingBefore?: string | null;
  page?: number;
  pageSize?: number;
}

export const MAX_TITLE_LENGTH = 250;
export const MAX_DESCRIPTION_LENGTH = 8000;
/** Mirrors EventRules.MaxRejectionReasonLength. */
export const MAX_REJECTION_REASON_LENGTH = 500;

/**
 * The lifecycle, as the API allows it. Kept beside the models so a screen can ask what a
 * given event may do next instead of hard-coding a button that answers 409.
 *
 * This mirrors EventRules.CanTransitionTo. The server decides; this only decides which
 * buttons are worth showing.
 */
const TRANSITIONS: Record<EventStatus, EventStatus[]> = {
  Draft: ['PendingApproval', 'Cancelled'],
  PendingApproval: ['Published', 'Draft', 'Cancelled'],
  Published: ['RegistrationClosed', 'Completed', 'Cancelled'],
  RegistrationClosed: ['Completed', 'Cancelled'],
  Completed: [],
  Cancelled: [],
};

export function allowedTransitions(status: EventStatus): EventStatus[] {
  return TRANSITIONS[status];
}

/**
 * The moves an **organizer** may make, which is a shorter list than the lifecycle allows.
 *
 * Approving a submission and sending one back are an Admin's, and they live on the approvals
 * screen rather than on the organizer's grid. Drawing them here would offer an organizer two
 * buttons that answer 403 - the thing `allowedTransitions` exists to prevent, one level up.
 *
 * Cancelling a submitted event stays, and deliberately: it is how an organizer whose event has
 * fallen through gives the room back without waiting for an Admin to reject it first.
 */
const ORGANIZER_ACTIONS: Record<EventStatus, EventStatus[]> = {
  Draft: ['PendingApproval', 'Cancelled'],
  PendingApproval: ['Cancelled'],
  Published: ['RegistrationClosed', 'Completed', 'Cancelled'],
  RegistrationClosed: ['Completed', 'Cancelled'],
  Completed: [],
  Cancelled: [],
};

export function organizerActions(status: EventStatus): EventStatus[] {
  return ORGANIZER_ACTIONS[status];
}

/**
 * Mirrors EventRules.IsEditable: a finished or called-off event is not rewritten, and neither
 * is one an Admin is currently reading in order to decide about it.
 */
export function isEditable(status: EventStatus): boolean {
  return status === 'Draft' || status === 'Published' || status === 'RegistrationClosed';
}

/**
 * Mirrors EventRules.HoldsTheVenue - what counts as occupying a room. A submitted event is
 * holding it: claiming the room is what submitting does (ADR-0206).
 */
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
