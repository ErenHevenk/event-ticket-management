import { EventStatus } from '../events/events.models';

/** Mirrors OrganizerReportDto. */
export interface OrganizerReport {
  totalEvents: number;
  totalTicketsIssued: number;
  totalCheckedIn: number;
  totalCapacity: number;
  overallOccupancyRatePercentage: number;
  averageRating: number | null;
  totalFeedbackCount: number;
  events: EventReportRow[];
}

/** Mirrors EventReportRowDto. */
export interface EventReportRow {
  eventId: string;
  eventTitle: string;
  status: EventStatus;
  capacity: number;
  ticketsIssued: number;
  checkedInCount: number;
  occupancyRatePercentage: number;
  averageRating: number | null;
  feedbackCount: number;
}
