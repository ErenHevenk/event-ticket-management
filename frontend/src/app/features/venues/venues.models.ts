/** Mirrors VenueDto. Capacity is here because the event form checks against it. */
export interface Venue {
  id: string;
  name: string;
  address: string;
  city: string;
  capacity: number;
}

/** Mirrors CreateVenueRequest and UpdateVenueRequest, which have the same shape. */
export interface VenueWriteRequest {
  name: string;
  address: string;
  city: string;
  capacity: number;
}
