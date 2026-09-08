namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// The one thing standing between <c>Ticket.AttendeeIdNumber</c> and an API response
/// (ADR-0019 decision 5). Masked here, at the DTO boundary, rather than per screen - the
/// unmasked value cannot leave a handler if nothing downstream ever receives it, which is a
/// stronger guarantee than trusting three separate consumers (my tickets, check-in, the CSV
/// export) to each remember not to forward it.
///
/// Same shape as <c>AttendeeCsvFormatter</c> and <c>TicketIssuer</c> - an <c>internal static
/// class</c>, not a DI-registered service, because this is string formatting with nothing to
/// wrap.
/// </summary>
internal static class AttendeeIdentityMasking
{
    /// <summary>
    /// A fixed-length mask prefix rather than one that preserves the original length - a
    /// masked value that was six characters long says "this was probably a passport, not a
    /// TC kimlik" just as clearly as the digits it hid would have.
    /// </summary>
    public static string? MaskLast4(string? rawIdNumber) =>
        rawIdNumber switch
        {
            null => null,
            { Length: <= 4 } => new string('•', rawIdNumber.Length),
            _ => "••••" + rawIdNumber[^4..]
        };
}
