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
  totalGrossRevenue: number;
  categories: CategoryReportRow[];
  events: EventReportRow[];
}

/** Mirrors CategoryReportRowDto. */
export interface CategoryReportRow {
  categoryId: string;
  categoryName: string;

  /**
   * The category's machine key, or null if an Admin added it (ADR-0208).
   *
   * The report table is another place a category is *read*, not chosen. Without the slug it
   * would print Cinema under a Turkish UI that already says Sinema everywhere else.
   */
  categorySlug: string | null;
  ticketsSold: number;
  grossRevenue: number;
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
  grossRevenue: number;
}
