using EventTicket.Application.Features.Ai.Dtos;

namespace EventTicket.Application.Features.Ai;

/// <summary>
/// Which assist outcomes belong in the audit trail, and what they are called there.
///
/// The brief asks for external-service failures to be logged (§12), and ADR-0102 asks for the
/// decision about *which* operations count to be written down rather than made by accident.
/// This is that decision for the assists: **only the outcomes where the provider was actually
/// reached and misbehaved.**
///
/// <see cref="AiFailureReason.Disabled"/> means no key is configured and nothing was called.
/// <see cref="AiFailureReason.NothingToProcess"/> means we decided there was nothing worth
/// sending. Neither is an external service failing - they are this installation's own
/// configuration and our own guard - and recording them would fill the trail with rows about
/// ourselves, on every button press of an unconfigured install. A trail nobody would read is
/// the failure mode ADR-0102 exists to avoid.
///
/// A *successful* assist is not recorded either. Nothing was written, nothing failed, and the
/// organizer edits the draft before anything is saved (ADR-0009).
///
/// The reason is the action rather than a detail column, because <c>audit_logs</c> has no
/// free-text column and these are four genuinely different events. The provider's own message
/// stays in the application log, where <c>GeminiAiService</c> already writes it.
/// </summary>
public static class AiAuditActions
{
    /// <summary>
    /// The assist is not an entity - nothing is persisted by either endpoint - so the trail
    /// names the feature rather than a row. The id is the event a summary was asked about,
    /// and null for a description draft, which belongs to no event yet.
    /// </summary>
    public const string EntityName = "Assist";

    /// <summary>
    /// The audit action for an outcome, or null when the outcome does not belong in the
    /// trail. Written as a switch so a new <see cref="AiFailureReason"/> has to be considered
    /// here rather than silently defaulting into the trail.
    /// </summary>
    public static string? ForOutcome(AiFailureReason? reason) => reason switch
    {
        AiFailureReason.Timeout => "AssistTimedOut",
        AiFailureReason.ProviderError => "AssistProviderFailed",
        AiFailureReason.RateLimited => "AssistRateLimited",
        AiFailureReason.EmptyResponse => "AssistReturnedNothing",

        AiFailureReason.Disabled => null,
        AiFailureReason.NothingToProcess => null,

        // Success, and anything added to the enum without a decision being made here.
        _ => null
    };
}
