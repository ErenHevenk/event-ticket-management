using System.Globalization;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;

namespace EventTicket.Application.Features.Events.Common;

/// <summary>
/// The reminder a ticket holder gets before their event (ADR-0213). One email per account per
/// event, listing every ticket that account holds for it - the same "one click, one email"
/// shape the ticket email uses for a party (ADR-0308).
/// </summary>
public static class EventReminderEmail
{
    /// <summary>
    /// Every venue is in one of Türkiye's 81 provinces (ADR-0210), so an event's own local time
    /// is Türkiye time - and that has been UTC+03:00 all year, with no daylight saving, since
    /// 2016. A fixed offset rather than a time-zone lookup, so the email reads the same on a
    /// Windows machine and in a container image that may carry no tz database at all.
    /// </summary>
    public static readonly TimeSpan TurkiyeOffset = TimeSpan.FromHours(3);

    public static EmailMessage Build(
        string recipientEmail,
        string recipientName,
        string eventTitle,
        DateTimeOffset startDate,
        string venueName,
        string venueAddress,
        IReadOnlyList<(Guid TicketId, string TicketNumber)> tickets,
        IAppUrlProvider appUrls)
    {
        var local = startDate.ToOffset(TurkiyeOffset);
        var when = local.ToString("dddd d MMMM yyyy 'at' HH:mm", CultureInfo.InvariantCulture);
        var shortWhen = local.ToString("ddd d MMM, HH:mm", CultureInfo.InvariantCulture);

        var lines = tickets
            .Select(ticket => $"{ticket.TicketNumber}: {appUrls.FrontendBaseUrl}/tickets/{ticket.TicketId}")
            .ToList();

        // One sentence per line. A body wrapped by hand in the source wraps again in the reader's
        // client, and "at Main Auditorium," then broke away from its own address.
        var ticketPart = tickets.Count == 1
            ? $"""
               Your ticket number is {tickets[0].TicketNumber}. The door scans its QR code, so open the link below to have it ready.

               {lines[0]}
               """
            : $"""
               You hold {tickets.Count} tickets, one per attendee. The door scans the QR code on each, so open the links below to have them ready.

               {string.Join('\n', lines)}
               """;

        // "Starts" and a date, never "tomorrow": the window stays open until the start, so a
        // reminder can just as well go out six hours before as twenty-four.
        //
        // The place reads as the event page shows it - the venue, then its address. No separate
        // city: an address already names its province, and appending venues.city printed
        // "Pendik, İstanbul, İstanbul" against the seeded venues.
        return new EmailMessage(
            recipientEmail,
            $"Reminder: {eventTitle} starts {shortWhen}",
            $"""
             Hi {recipientName},

             {eventTitle} is coming up.

             When:  {when} (Türkiye time)
             Where: {venueName} — {venueAddress}

             {ticketPart}

             See you there.
             """);
    }
}
