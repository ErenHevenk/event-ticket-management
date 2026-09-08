using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// The emails a ticket ever sends - built here so <c>RegisterForEventCommandHandler</c> and the
/// waitlist promotion inside <c>CancelTicketCommandHandler</c> (ADR-0302) share the same copy
/// rather than messages that drift apart the first time either one is edited. See ADR-0307.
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

    /// <summary>
    /// A waitlist promotion (ADR-0302) is always exactly one ticket - there is no party to list,
    /// so this stays its own function rather than <see cref="BuildForRegistration"/> called with
    /// one entry. The wording differs too: someone who was queued needs to be told why a ticket
    /// suddenly exists, not just handed a link.
    /// </summary>
    public static EmailMessage BuildForPromotion(
        string recipientEmail,
        string recipientName,
        string eventTitle,
        Guid ticketId,
        string ticketNumber,
        IAppUrlProvider appUrls)
    {
        var link = $"{appUrls.FrontendBaseUrl}/tickets/{ticketId}";

        return new EmailMessage(
            recipientEmail,
            $"Your ticket for {eventTitle}",
            $"""
             Hi {recipientName},

             A seat opened up at {eventTitle}, and you've been moved off the waitlist onto a
             ticket for it. Your ticket number is {ticketNumber} - open the link below any time
             to see the QR code the door will scan.

             {link}

             See you there.
             """);
    }
}
