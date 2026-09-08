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
 * Which message to put on screen for each reason. Translation keys rather than sentences:
 * the reason is decided when the call answers, and the wording has to follow a later
 * language change rather than staying in the one that was active at the time. The mapping
 * lives here rather than being sent by the API so the wording stays a frontend concern, and
 * so an unrecognised reason still says something.
 *
 * Both callers resolve these through `TranslationService.t`.
 */
export const AI_FAILURE_MESSAGES: Record<AiFailureReason, string> = {
  Disabled: 'assistant.failureDisabled',
  Timeout: 'assistant.failureTimeout',
  ProviderError: 'assistant.failureProviderError',
  RateLimited: 'assistant.failureRateLimited',
  EmptyResponse: 'assistant.failureEmptyResponse',
  NothingToProcess: 'assistant.failureNothingToProcess',
};

/** The translation key for a failure reason, including one this build has never heard of. */
export function describeFailure(reason: AiFailureReason | null): string {
  if (reason && reason in AI_FAILURE_MESSAGES) {
    return AI_FAILURE_MESSAGES[reason];
  }

  return 'assistant.failureGeneric';
}
