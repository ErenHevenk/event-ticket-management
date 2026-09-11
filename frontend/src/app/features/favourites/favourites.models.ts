import { EventStatus } from '../events/events.models';

/**
 * Mirrors FavouriteDto - one favourited event, carrying enough of the event's own shape that
 * My favourites needs no second request per row (the same reasoning `EventListItem` already
 * gives for carrying venue and category names rather than only their ids).
 */
export interface Favourite {
  eventId: string;
  eventTitle: string;
  categoryName: string;

  /** The category's machine key, or null if an Admin added it (ADR-0208). */
  categorySlug: string | null;
  venueName: string;
  startDate: string;
  endDate: string;

  /** What one ticket costs, in lira. Zero means free (ADR-0020 §3). */
  price: number;

  status: EventStatus;
  /**
   * The event's **cover** - a favourite is a card, and a card shows the banner (ADR-0212).
   * The field keeps the name the endpoint gives it; only its source moved.
   */
  imageUrl: string | null;

  /** When it was favourited - the list order. */
  createdDate: string;
}
