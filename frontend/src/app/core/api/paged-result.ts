/**
 * Mirrors PagedResult<T>, the shape every list endpoint answers with.
 *
 * It lives in core rather than in a feature folder because four features return it. The
 * copy in features/feedback predates this file and can move here whenever its owner is
 * touching it anyway.
 */
export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPrevious: boolean;
  hasNext: boolean;
}
