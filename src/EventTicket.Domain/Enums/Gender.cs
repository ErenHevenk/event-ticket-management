namespace EventTicket.Domain.Enums;

/// <summary>
/// Picked from a control, never typed (ADR-0019 decision 4). Shared by two places it is
/// collected - a participant's own profile (ADR-0104) and, snapshotted rather than joined, a
/// ticket's attendee (ADR-0306) - one vocabulary rather than two that happen to agree.
/// "Prefer not to say" is a real, chartable answer, not an escape hatch -
/// <c>AttendeeDistributionAggregator</c> (#79) counts it as its own slice like any other member.
///
/// Exactly these three names, matching <c>AttendeeDistributionAggregator.GenderFemale</c> /
/// <c>GenderMale</c> / <c>GenderPreferNotToSay</c> and the frontend's <c>dashboard.slice.*</c>
/// keys character for character - the aggregator string-matches on this enum's own
/// <c>ToString()</c>, and a value it does not recognise silently folds into "prefer not to say"
/// rather than erroring, which is the wrong way to discover a spelling mismatch. There is no
/// "Other" here for the same reason: the chart this feeds has never had a bucket for one.
///
/// Stored as a string (ADR-0006).
/// </summary>
public enum Gender
{
    Female = 1,

    Male = 2,

    PreferNotToSay = 3
}
