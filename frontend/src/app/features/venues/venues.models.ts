/** Mirrors VenueDto. Capacity is here because the event form checks against it. */
export interface Venue {
  id: string;
  name: string;
  address: string;
  city: string;
  capacity: number;
}
