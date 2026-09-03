/** Mirrors WaitlistEntryDto - one row of "my waitlist". */
export interface WaitlistEntry {
  eventId: string;
  eventTitle: string;
  eventStartDate: string;
  position: number;
  createdDate: string;
}
