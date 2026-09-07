/** Mirrors CheckInResultDto. */
export interface CheckInResult {
  id: string;
  ticketId: string;
  eventId: string;
  eventTitle: string;
  ticketNumber: string;
  participantName: string;
  checkedInDate: string;
}

/** Mirrors EventDashboardMetricsDto and the DashboardUpdated hub payload. */
export interface EventDashboardMetrics {
  eventId: string;
  eventTitle: string;
  totalCapacity: number;
  totalTicketsIssued: number;
  checkedInCount: number;
  remainingAttendees: number;
  occupancyRatePercentage: number;
  recentCheckIns: RecentCheckIn[];
}

/** Mirrors EventDashboardDistributionsDto. */
export interface EventDashboardDistributions {
  eventId: string;
  charts: DistributionChart[];
}

/** Mirrors EventDashboardRevenueDto. */
export interface EventDashboardRevenue {
  eventId: string;
  ticketsSold: number;
  grossRevenue: number;
}

export type DistributionMetric = 'Gender' | 'Age' | 'Nationality';

export interface DistributionChart {
  metric: DistributionMetric;
  title: string;
  slices: DistributionSlice[];
}

export interface DistributionSlice {
  key: string;
  label: string;
  count: number;
}

/** Mirrors RecentCheckInDto. */
export interface RecentCheckIn {
  checkInId: string;
  participantName: string;
  ticketNumber: string;
  checkedInDate: string;
}

/** Mirrors CheckInRecordedDto. */
export interface CheckInRecorded {
  checkInId: string;
  eventId: string;
  participantName: string;
  ticketNumber: string;
  checkedInDate: string;
}

export const CHECK_IN_ERROR_CODES = {
  ticketCancelled: 'TICKET_CANCELLED',
  ticketAlreadyCheckedIn: 'TICKET_ALREADY_CHECKED_IN',
  eventNotAdmitting: 'EVENT_NOT_ADMITTING',
} as const;
