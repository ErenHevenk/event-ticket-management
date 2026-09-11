using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// One event's worth of a registration or a checkout: the event itself, the window it must be
/// open in, ADR-0022's deferred fields, the personal cap, and the seats a party of this size
/// needs. Extracted from <c>RegisterForEventCommandHandler</c> when checkout (#108) grew a
/// second caller for exactly these rules - see #108's own issue: "the command you own grows a
/// caller, not a second implementation... or the capacity lock exists in two versions and one
/// of them is wrong."
///
/// Neither method opens the row lock or calls <c>SaveChangesAsync</c>. That stays the caller's
/// job - free registration locks and saves once, per event; checkout locks every event in the
/// order at once (<c>IRowLock.OnEventsAsync</c>) and saves once at the end, so a line that
/// fails here throws before anything from an earlier line in the same order has reached the
/// database.
/// </summary>
internal static class TicketRegistrar
{
    /// <summary>
    /// Loads one event with everything a registration or checkout line needs to decide
    /// against. <see cref="NotFoundException"/> rather than a refusal that names the event -
    /// there is nothing to name yet.
    /// </summary>
    public static async Task<Event> LoadEventAsync(
        IApplicationDbContext context, Guid eventId, CancellationToken cancellationToken) =>
        await context.Events
            .AsNoTracking()
            .Include(e => e.Category)
            // The venue comes back with it because the ticket this returns carries where to
            // go, and a participant who has just registered should not have to open a second
            // screen to find out.
            .Include(e => e.Venue)
            .Include(e => e.RequiredFields)
            .SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), eventId);

    /// <summary>
    /// Checks the window, ADR-0022's deferred fields, duplicate attendee identity, the
    /// ten-ticket personal cap and the event's remaining capacity for this one party, in that
    /// order - matching the order registration always checked them in - and only once every
    /// one of those passes, stages a ticket per attendee via <see cref="TicketIssuer.IssueAsync"/>. Throws
    /// <see cref="ConflictException"/> (via <c>RegistrationConflicts.ForEvent</c>) naming
    /// <paramref name="event"/>'s id on the first problem found, rather than collecting every
    /// one - the same "report the first, not all of them" choice a single-event registration
    /// already made.
    /// </summary>
    public static async Task<IReadOnlyList<Ticket>> ValidateAndIssueAsync(
        IApplicationDbContext context,
        ITicketNumberGenerator ticketNumberGenerator,
        Event @event,
        Guid userId,
        IReadOnlyList<AttendeeDetails> attendees,
        DateTimeOffset now,
        decimal pricePaid,
        Guid? purchaseId,
        CancellationToken cancellationToken)
    {
        if (!EventRules.IsRegistrationOpen(@event, now))
        {
            throw RegistrationConflicts.ForEvent(
                @event.Id, "Registration is not open for this event.",
                TicketErrorCodes.RegistrationNotOpen);
        }

        var deferredFields = @event.RequiredFields
            .Select(required => required.Field)
            .Where(field => field is AttendeeField.Nationality or AttendeeField.IdNumber)
            .ToList();

        if (deferredFields.Count > 0)
        {
            for (var index = 0; index < attendees.Count; index++)
            {
                var missing = deferredFields.Where(field => IsMissing(attendees[index], field)).ToList();
                if (missing.Count > 0)
                {
                    throw RegistrationConflicts.ForEvent(
                        @event.Id,
                        DescribeMissingAttendeeFields(index, attendees.Count, missing),
                        TicketErrorCodes.MissingRequiredAttendeeField);
                }
            }
        }

        await RefuseDuplicateAttendeesAsync(context, @event.Id, attendees, cancellationToken);

        var existingActiveForUser = await context.Tickets
            .CountAsync(
                ticket => ticket.EventId == @event.Id
                    && ticket.UserId == userId
                    && ticket.Status != TicketStatus.Cancelled,
                cancellationToken);

        if (!TicketRules.IsWithinPersonalCap(existingActiveForUser, attendees.Count))
        {
            throw RegistrationConflicts.ForEvent(
                @event.Id,
                $"You already hold {existingActiveForUser} ticket(s) for this event; " +
                $"registering {attendees.Count} more would pass the " +
                $"{TicketRules.MaxTicketsPerPersonPerEvent}-ticket limit.",
                TicketErrorCodes.PersonalCapExceeded);
        }

        var occupiedSeats = await context.Tickets
            .Where(ticket => ticket.EventId == @event.Id && ticket.Status != TicketStatus.Cancelled)
            .CountAsync(cancellationToken);

        if (!TicketRules.HasSeatsLeftForParty(@event.Capacity, occupiedSeats, attendees.Count))
        {
            var availableSeats = @event.Capacity - occupiedSeats;

            // register-button.ts used to string-match this exact message to decide whether to
            // offer the waitlist - it now keys on FullyBooked instead (#186), so the message
            // itself is free to reword. The shortfall case below carries its own code for the
            // same reason "fully booked" would be misleading when three of five seats exist.
            if (availableSeats <= 0)
            {
                throw RegistrationConflicts.ForEvent(
                    @event.Id, "This event is fully booked.", TicketErrorCodes.FullyBooked);
            }

            throw RegistrationConflicts.ForEvent(
                @event.Id,
                $"Only {availableSeats} seat(s) are left for this event; you asked for {attendees.Count}.",
                TicketErrorCodes.NotEnoughSeatsForParty);
        }

        var tickets = new List<Ticket>(attendees.Count);
        foreach (var attendee in attendees)
        {
            tickets.Add(await TicketIssuer.IssueAsync(
                context, ticketNumberGenerator, @event.Id, userId, now, cancellationToken,
                attendee, pricePaid, purchaseId));
        }

        return tickets;
    }

    /// <summary>ADR-0022's two deferred fields only - never called with anything else.</summary>
    private static bool IsMissing(AttendeeDetails attendee, AttendeeField field) => field switch
    {
        AttendeeField.Nationality => attendee.Nationality is null,
        AttendeeField.IdNumber => string.IsNullOrWhiteSpace(attendee.IdNumber),
        _ => throw new InvalidOperationException(
            $"{field} is not one of ADR-0022's deferred fields - it should never reach here."),
    };

    /// <summary>
    /// Names which of the party this is about, only when the party is more than one person -
    /// a solo registration has nothing to disambiguate and "attendee 1" would just be noise.
    /// </summary>
    private static string DescribeMissingAttendeeFields(
        int attendeeIndex, int partySize, IReadOnlyList<AttendeeField> missingFields)
    {
        var names = missingFields.Select(field => field switch
        {
            AttendeeField.Nationality => "a nationality",
            AttendeeField.IdNumber => "a national ID or passport number",
            _ => throw new InvalidOperationException(
                $"{field} is not one of ADR-0022's deferred fields - it should never reach here."),
        });

        var who = partySize > 1 ? $"attendee {attendeeIndex + 1}" : "this registration";

        return $"This event also asks for {string.Join(" and ", names)} for {who}. " +
            "Add it before registering.";
    }

    /// <summary>
    /// One seat per person: the same attendee details cannot occupy two held tickets at the
    /// same event, whether they arrive in one party or across two registrations. Cancelled
    /// tickets have given the seat back and do not keep the name.
    /// </summary>
    private static async Task RefuseDuplicateAttendeesAsync(
        IApplicationDbContext context,
        Guid eventId,
        IReadOnlyList<AttendeeDetails> attendees,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < attendees.Count; index++)
        {
            for (var earlier = 0; earlier < index; earlier++)
            {
                if (Matches(attendees[index], attendees[earlier]))
                {
                    throw DuplicateAttendeeConflict(eventId);
                }
            }
        }

        var occupying = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == eventId && ticket.Status != TicketStatus.Cancelled)
            .Select(ticket => new AttendeeDetails(
                ticket.AttendeeFirstName,
                ticket.AttendeeSurname,
                ticket.AttendeeDateOfBirth,
                ticket.AttendeeGender,
                ticket.AttendeeNationality,
                ticket.AttendeeIdNumber))
            .ToListAsync(cancellationToken);

        foreach (var attendee in attendees)
        {
            if (occupying.Any(held => Matches(attendee, held)))
            {
                throw DuplicateAttendeeConflict(eventId);
            }
        }
    }

    private static bool Matches(AttendeeDetails left, AttendeeDetails right) =>
        TicketRules.AreTheSameAttendee(
            left.FirstName, left.Surname, left.DateOfBirth, left.Gender, left.Nationality, left.IdNumber,
            right.FirstName, right.Surname, right.DateOfBirth, right.Gender, right.Nationality, right.IdNumber);

    private static ConflictException DuplicateAttendeeConflict(Guid eventId) =>
        RegistrationConflicts.ForEvent(
            eventId,
            "You already hold a ticket for this event with these attendee details.",
            TicketErrorCodes.DuplicateAttendee);
}
