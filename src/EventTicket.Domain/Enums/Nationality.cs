namespace EventTicket.Domain.Enums;

/// <summary>
/// A participant's own choice on their profile, from a fixed list rather than free text - the
/// same six names <see cref="Gender"/> mirrors from Intern 4's dashboard
/// (<c>dashboard.slice.*</c> on the frontend), one per language the product ships in plus a
/// catch-all rather than an exhaustive country list nobody downstream asked for.
///
/// Stored as a string per ADR-0006.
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
