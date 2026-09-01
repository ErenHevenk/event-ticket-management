/** Mirrors AiFailureReason. */
export type AiFailureReason =
  | 'Disabled'
  | 'Timeout'
  | 'ProviderError'
  | 'RateLimited'
  | 'EmptyResponse'
  | 'NothingToProcess';

/** Mirrors AiAssistResponseDto. Note that a failure still arrives as HTTP 200. */
export interface AiAssistResponse {
  success: boolean;
  text: string | null;
  failureReason: AiFailureReason | null;
}

/** Mirrors GenerateAiDescriptionCommand. There is no free-form prompt field by design. */
export interface GenerateDescriptionRequest {
  title: string;
  category: string;
  targetAudience: string | null;
  durationHours: number | null;
  notes: string | null;
}

/**
 * What to put on screen for each reason. Written here rather than sent by the API so the
 * wording stays a frontend concern, and so an unrecognised reason still says something.
 */
export const AI_FAILURE_MESSAGES: Record<AiFailureReason, string> = {
  Disabled: 'The writing assistant is not configured on this server.',
  Timeout: 'The assistant took too long to answer. Try again, or write it yourself.',
  ProviderError: 'The assistant is unavailable right now. Your work is unaffected.',
  RateLimited: 'The assistant is busy. Give it a moment and try again.',
  EmptyResponse: 'The assistant came back with nothing. Try again with a few more details.',
  NothingToProcess: 'There are no comments to summarise yet.',
};

export function describeFailure(reason: AiFailureReason | null): string {
  if (reason && reason in AI_FAILURE_MESSAGES) {
    return AI_FAILURE_MESSAGES[reason];
  }

  return 'The assistant could not help this time. Your work is unaffected.';
}
