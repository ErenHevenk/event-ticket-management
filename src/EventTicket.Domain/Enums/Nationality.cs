namespace EventTicket.Domain.Enums;

/// <summary>
/// A participant's own choice on their profile, from a fixed list rather than free text - one
/// per language the product ships in, plus a catch-all, mirroring the dashboard's own
/// <c>dashboard.slice.*</c> keys (#79) rather than an exhaustive country list nobody
/// downstream asked for. ADR-0019's own rule: this list tracks `languages.ts` - a language
/// joining the UI means a value joins here too, `France` being the first case of it.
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

    France = 6,

    Other = 7
}
