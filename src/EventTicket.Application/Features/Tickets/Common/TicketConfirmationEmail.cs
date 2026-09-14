using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// The emails a ticket ever sends - built here so the one place that sends them, currently
/// <c>RegisterForEventCommandHandler</c>, stays free of message copy. See ADR-0308.
/// </summary>
public static class TicketConfirmationEmail
{
    /// <summary>
    /// One or more tickets from a single registration - a party of friends registered together
    /// (ADR-0306) is one click and gets one email, not one per attendee landing in the same
    /// inbox. The registrant is the only recipient either way: a friend has no account and no
    /// email of their own on file (ADR-0019), so there is nobody else to send a ticket to.
    /// </summary>
    public static EmailMessage BuildForRegistration(
        string recipientEmail,
        string recipientName,
        string eventTitle,
        IReadOnlyList<(Guid TicketId, string TicketNumber)> tickets,
        IAppUrlProvider appUrls)
    {
        var lines = tickets
            .Select(ticket => $"{ticket.TicketNumber}: {appUrls.FrontendBaseUrl}/tickets/{ticket.TicketId}")
            .ToList();

        var body = tickets.Count == 1
            ? $"""
               Hi {recipientName},

               You're going to {eventTitle}. Your ticket number is {tickets[0].TicketNumber} -
               open the link below any time to see the QR code the door will scan.

               {lines[0]}

               See you there.
               """
            : $"""
               Hi {recipientName},

               You're going to {eventTitle} - {tickets.Count} tickets, one per attendee. Open
               each link below any time to see the QR code the door will scan for that ticket.

               {string.Join('\n', lines)}

               See you there.
               """;

        return new EmailMessage(recipientEmail, $"Your ticket for {eventTitle}", body);
    }
}
