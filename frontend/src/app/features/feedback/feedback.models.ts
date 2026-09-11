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

/**
 * Mirrors PublicFeedbackDto - one review as the event page shows it to anybody at all.
 *
 * Narrower than `Feedback` on purpose: there is no `userId` on a review a signed-out
 * visitor can read, and there is not going to be one (ADR-0509).
 */
export interface PublicFeedback {
  id: string;
  authorName: string;
  rating: number;
  comment: string | null;
  createdDate: string;
}

/**
 * Mirrors PublicEventFeedbackDto.
 *
 * `totalCount` is how many people rated the event and is what `averageRating` is over.
 * `comments.totalCount` is how many of them also wrote something - only those are listed,
 * because a rating on its own would be an empty card. The two differing is correct.
 */
export interface PublicEventFeedback {
  eventId: string;
  totalCount: number;
  averageRating: number;
  ratingDistribution: Record<string, number>;
  comments: PagedResult<PublicFeedback>;
}
