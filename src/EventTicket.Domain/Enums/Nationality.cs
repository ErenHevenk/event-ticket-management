namespace EventTicket.Domain.Enums;

/// <summary>
/// A fixed list, never free text (ADR-0019 decision 4) - bound to <c>languages.ts</c>, not to a
/// count: adding a language means adding its nationality here, in the same order, in the same
/// change (ADR-0019 amendment, 2026-09-07). <see cref="Other"/> exists so nobody is locked out
/// of registering for having the wrong passport.
///
/// Shared by two places it is collected - a participant's own profile (ADR-0104) and,
/// snapshotted rather than joined, a ticket's attendee (ADR-0306) - one vocabulary rather than
/// two that happen to agree. Member names match
/// <c>AttendeeDistributionAggregator.NationalityDeutschland</c> / <c>NationalityItalia</c> and
/// the frontend's <c>dashboard.slice.*</c> keys character for character, native spelling and
/// all - the aggregator string-matches on this enum's own <c>ToString()</c>, and "Germany" or
/// "Italy" here would silently fold every German or Italian attendee into the "Other" slice
/// instead of erroring.
///
/// Stored as a string (ADR-0006).
/// </summary>
public enum Nationality
{
    UnitedKingdom = 1,

    Turkiye = 2,

    Deutschland = 3,

    Russia = 4,

    Italia = 5,

    France = 6,

    Other = 7
}
