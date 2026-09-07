namespace EventTicket.Domain.Enums;

/// <summary>
/// The fixed vocabulary of attendee details an event may require at registration.
///
/// The organizer picks a subset of these while writing the event, and that subset is the
/// only thing that causes a participant to be asked for any of them. Three modules read it:
/// this one stores it, Intern 3 collects exactly these onto the ticket, and Intern 4 charts
/// the ones that have a distribution worth seeing.
///
/// Stored as strings (ADR-0006), so the numbers are free and the column reads in `psql`.
/// </summary>
public enum AttendeeField
{
    FirstName = 1,

    Surname = 2,

    /// <summary>
    /// A birth date, not an age. An age stored as a number is wrong the following year and
    /// nothing in the row says whether a 24 is stale or fresh, so the date is what is
    /// collected and the age is derived wherever it is shown - see ADR-0019 decision 3.
    ///
    /// The dashboard's age-band chart is gated on <b>this</b> member.
    /// </summary>
    DateOfBirth = 3,

    Gender = 4,

    Nationality = 5,

    /// <summary>
    /// A national ID (TC kimlik) or passport number, and the one member of this list that is
    /// a different class of data from the rest.
    ///
    /// Ticking it is the only thing in the system that causes anyone to be asked for one: it
    /// is never collected-and-hidden, it is never sent and never stored unless the event
    /// asked. It is also never charted, never written to a log or the audit trail, and not
    /// in the CSV export (ADR-0303). Responses carry the last four digits only.
    /// </summary>
    IdNumber = 6
}
