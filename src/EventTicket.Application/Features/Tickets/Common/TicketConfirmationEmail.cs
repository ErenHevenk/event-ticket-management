using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// The one email a ticket ever sends - built here so <c>RegisterForEventCommandHandler</c> and
/// the waitlist promotion inside <c>CancelTicketCommandHandler</c> (ADR-0302) share the exact
/// same copy rather than two messages that drift apart the first time either one is edited. See
/// ADR-0306 for the bonus feature itself.
/// </summary>
public static class TicketConfirmationEmail
{
    /// <summary>
    /// <paramref name="wasPromoted"/> is the only thing that varies: someone who registered
    /// directly is told their ticket is ready, someone who was queued is told why a ticket
    /// suddenly exists - the same distinction the screen itself would need to make, and one a
    /// shared subject line and body cannot paper over.
    /// </summary>
    public static EmailMessage Build(
        string recipientEmail,
        string recipientName,
        string eventTitle,
        Guid ticketId,
        string ticketNumber,
        bool wasPromoted,
        IAppUrlProvider appUrls)
    {
        var link = $"{appUrls.FrontendBaseUrl}/tickets/{ticketId}";

        var opening = wasPromoted
            ? $"A seat opened up at {eventTitle}, and you've been moved off the waitlist onto a ticket for it."
            : $"You're going to {eventTitle}.";

        return new EmailMessage(
            recipientEmail,
            $"Your ticket for {eventTitle}",
            $"""
             Hi {recipientName},

             {opening} Your ticket number is {ticketNumber} - open the link below any time to
             see the QR code the door will scan.

             {link}

             See you there.
             """);
    }
}
