namespace EventTicket.Domain.Enums;

/// <summary>
/// A participant's own choice on their profile, from a fixed list rather than free text -
/// Intern 4's dashboard groups by exactly these three names (<c>dashboard.slice.*</c> on the
/// frontend), so the vocabulary is fixed here rather than left open for a chart to guess at.
///
/// Stored as a string per ADR-0006.
/// </summary>
public enum Gender
{
    Female = 1,

    Male = 2,

    PreferNotToSay = 3
}
