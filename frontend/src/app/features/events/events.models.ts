import { formatTry } from '../../core/i18n/format-try';
import { Language } from '../../core/i18n/languages';

/** Mirrors EventStatus. Enums travel as their names, so these are the wire values. */
export type EventStatus =
  | 'Draft'
  | 'PendingApproval'
  | 'Published'
  | 'RegistrationClosed'
  | 'Completed'
  | 'Cancelled';

/**
 * Mirrors EventTimeframe. Which side of now an event sits on, derived from its end date
 * rather than its status (ADR-0020 §7).
 */
export type EventTimeframe = 'Upcoming' | 'Past';

/** Mirrors EventListItemDto - one row of a list. */
export interface EventListItem {
  id: string;
  title: string;
  categoryId: string;
  categoryName: string;

  /**
   * The category's machine key, or null if an Admin added it (ADR-0208).
   *
   * Here rather than only on the categories endpoint because the two places a participant
   * reads a category - the list card and the detail - have an event, not a Category. Without
   * it a Turkish panel says Sinema over a card that says Cinema, which is the mixed-language
   * outcome the decision exists to avoid, one click later.
   */
  categorySlug: string | null;
  venueId: string;
  venueName: string;
  startDate: string;
  endDate: string;
  registrationStartDate: string;
  registrationEndDate: string;
  capacity: number;

  /**
   * What one ticket costs, in lira. Zero means free - and a free event is checked out like
   * any other, reaching a total of zero that is confirmed rather than paid (ADR-0507, which
   * withdraws ADR-0020 section 3's separate free-event flow and leaves its price ruling
   * standing).
   *
   * The symbol and the grouping are this side's job and follow the chosen language; there is
   * no currency on the wire, deliberately (ADR-0020 section 2).
   */
  price: number;

  status: EventStatus;

  /**
   * Why an Admin sent it back, or null. Only ever set on a rejected, not-yet-resubmitted
   * Draft. On the list because the organizer grid is where they decide what to do next.
   */
  rejectionReason: string | null;

  /**
   * The wide banner across the top of the event page. Never null: both photographs are
   * required (ADR-0212).
   */
  coverImageUrl: string;

  /** The portrait artwork beside the description. Never null, for the same reason. */
  posterImageUrl: string;
}

/** Mirrors TrendingEventDto: one row of the "most favourited" carousel. */
export interface TrendingEvent {
  id: string;
  title: string;
  categoryName: string;
  categorySlug: string | null;
  venueName: string;
  venueCity: string;
  startDate: string;
  price: number;
  coverImageUrl: string;

  /** How many participants have this event favourited - the figure the carousel is sorted by. */
  favouriteCount: number;
}

/** Mirrors EventDetailDto. */
export interface EventDetail extends EventListItem {
  description: string | null;
  organizerId: string;
  organizerName: string;
  venueAddress: string;
  venueCapacity: number;
  createdDate: string;

  /**
   * What registration collects for this event. A set, sorted by stored name rather than by
   * the vocabulary, so ask whether a field is in it and not where. Never empty: the two
   * names are always in it.
   */
  requiredAttendeeFields: AttendeeField[];
}

/** Mirrors CreateEventRequest and UpdateEventRequest, which have the same shape. */
export interface EventWriteRequest {
  venueId: string;
  categoryId: string;
  title: string;
  description: string | null;
  coverImageUrl: string;
  posterImageUrl: string;
  startDate: string;
  endDate: string;
  registrationStartDate: string;
  registrationEndDate: string;
  capacity: number;

  /** Zero means free. */
  price: number;

  /** The two names are added by the API if they are not here, so this is never rejected. */
  requiredAttendeeFields: AttendeeField[];
}

export interface PublicEventFilters {
  search?: string | null;
  categoryId?: string | null;
  venueId?: string | null;
  city?: string | null;
  status?: EventStatus | null;
  startingFrom?: string | null;
  startingBefore?: string | null;

  /**
   * Inclusive price bounds, in lira, and either may stand alone. `maxPrice: 0` is how you ask
   * for free events - it works because free is a price of zero rather than a flag
   * (ADR-0020 §3), and it is the reason the query builder tests these against null rather
   * than for truthiness.
   */
  minPrice?: number | null;
  maxPrice?: number | null;

  /** Which side of now, from the event's end date rather than its status (ADR-0020 §7). */
  timeframe?: EventTimeframe | null;

  page?: number;
  pageSize?: number;
}

export const MAX_TITLE_LENGTH = 250;
export const MAX_DESCRIPTION_LENGTH = 8000;
/** Mirrors EventRules.MaxImageUrlLength - the cap on each photograph URL. */
export const MAX_IMAGE_URL_LENGTH = 1000;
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
 * Mirrors EventRules.IsOnTheBoard (ADR-0511). A cancelled event is off every screen, not
 * only the public catalogue.
 */
export function isOnTheBoard(status: EventStatus): boolean {
  return status !== 'Cancelled';
}

/** Public catalogue — the same hide, named for the list and the home showcase. */
export function isInPublicCatalogue(status: EventStatus): boolean {
  return isOnTheBoard(status);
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

/**
 * Mirrors AttendeeField - the closed vocabulary of details registration may collect.
 * Enums travel as their names, so these are the wire values.
 */
export type AttendeeField =
  | 'FirstName'
  | 'Surname'
  | 'DateOfBirth'
  | 'Gender'
  | 'Nationality'
  | 'IdNumber';

/**
 * Mirrors AttendeeFieldRules.All: the order the picker offers them in.
 *
 * The API answers with the set sorted by stored name instead, which is deliberate on that
 * side - it is a set, and there the point is that the same event always answers the same
 * way. Presentation order is this list's job.
 */
export const ATTENDEE_FIELDS: readonly AttendeeField[] = [
  'FirstName',
  'Surname',
  'DateOfBirth',
  'Gender',
  'Nationality',
  'IdNumber',
];

/**
 * Mirrors AttendeeFieldRules.AlwaysCollected. Shown ticked and locked: a ticket bought for
 * a friend has no profile to take a name from, and a ticket with nobody's name on it is of
 * no use at the door.
 */
export const ALWAYS_COLLECTED_ATTENDEE_FIELDS: readonly AttendeeField[] = [
  'FirstName',
  'Surname',
];

export function isAttendeeFieldOptional(field: AttendeeField): boolean {
  return !ALWAYS_COLLECTED_ATTENDEE_FIELDS.includes(field);
}

/**
 * Mirrors EventRules.RequiredFieldsAreMutable: the set is fixed once the event is submitted,
 * because tickets are issued against it (ADR-0207).
 *
 * Narrower than `isEditable` on purpose - a Published event can still be renamed.
 */
export function attendeeFieldsAreMutable(status: EventStatus): boolean {
  return status === 'Draft';
}

/**
 * What a ticket costs, on screen.
 *
 * Zero is not `0,00 ₺`. Free is a different answer to "what does this cost" rather than a
 * small number, and printing the formatted zero makes a participant read a price before
 * realising there is not one (ADR-0020 §3, where free is a price of zero on the wire
 * precisely so that the screens can say this in one place).
 *
 * One implementation for the card, the detail and the organizer grid, the same reason
 * `eventCategoryLabel` has one: the three are read one click apart, and a card saying
 * `0,00 ₺` over a detail saying Free is the mixed answer that costs trust. The symbol and
 * the grouping stay in `formatTry`, which the dashboard and the reports already share.
 */
export function eventPriceLabel(
  i18n: { t: (key: string) => string; language: () => Language },
  price: number,
): string {
  return price === 0 ? i18n.t('event.free') : formatTry(price, i18n.language());
}
