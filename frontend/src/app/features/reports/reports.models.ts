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
