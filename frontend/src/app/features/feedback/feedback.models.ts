/** Mirrors FeedbackDto. */
export interface Feedback {
  id: string;
  eventId: string;
  userId: string;
  userName: string;
  rating: number;
  comment: string | null;
  createdDate: string;
}

/** Mirrors FeedbackSummaryStatsDto. Keys of the distribution are the stars, 1 through 5. */
export interface FeedbackSummaryStats {
  eventId: string;
  totalCount: number;
  averageRating: number;
  ratingDistribution: Record<string, number>;
}

/** Mirrors PagedResult<T>. */
export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPrevious: boolean;
  hasNext: boolean;
}

export interface SubmitFeedbackRequest {
  rating: number;
  comment: string | null;
}

export const RATING_RANGE = { min: 1, max: 5 } as const;

export const MAX_COMMENT_LENGTH = 2000;
