namespace EventTicket.Domain.Enums;

/// <summary>
/// A fixed list, never free text (ADR-0019 decision 4) - the five nationalities the product's
/// own languages cover, matching <c>languages.ts</c> exactly (English/Türkçe/Deutsch/
/// Русский/Italiano), plus <see cref="Other"/> so nobody is locked out of registering for
/// having the wrong passport.
///
/// Member names match <c>AttendeeDistributionAggregator.NationalityDeutschland</c> /
/// <c>NationalityItalia</c> character for character, native spelling and all - the aggregator
/// string-matches on this enum's own <c>ToString()</c>, and "Germany" or "Italy" here would
/// silently fold every German or Italian attendee into the "Other" slice instead of erroring.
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

    Other = 6
}
