using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;

public sealed class RegisterForEventCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    IRowLock rowLock,
    IQrCodeGenerator qrCodeGenerator,
    ITicketNumberGenerator ticketNumberGenerator,
    IAuditTrail auditTrail,
    IEmailSender emailSender,
    IAppUrlProvider appUrls)
    : IRequestHandler<RegisterForEventCommand, IReadOnlyList<TicketDetailsDto>>
{
    public async Task<IReadOnlyList<TicketDetailsDto>> Handle(
        RegisterForEventCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // #76's gate: nobody registers for anything - themselves or a friend - until their
        // own profile is complete. Checked first and outside the event lock below: it is a
        // fact about the caller, not the event, so it costs nothing to refuse before a lock
        // is even taken. Kept rather than re-fetched later - its Name is also the fallback
        // for a ticket with no snapshotted attendee name, below.
        var registrant = await context.Users
            .AsNoTracking()
            .SingleAsync(user => user.Id == userId, cancellationToken);

        if (!ProfileRules.IsComplete(registrant))
        {
            throw new ConflictException("Complete your profile before registering for an event.");
        }

        // ADR-0022, the other half of #76's gate: date of birth and gender are the account's
        // own business, checked once above regardless of what is being registered for.
        // Nationality and the ID number are not - ADR-0019 §5 already said the ID number is
        // asked for only when an event's own selection asks for it, and this extends that to
        // nationality for the same reason. Checked below, once the event (and its selection)
        // is known, against what was actually submitted for each attendee.

        // An absent or empty list means exactly one, unattributed ticket - what registration
        // did before attendee details existed, so a caller that has not been updated to send
        // any keeps working exactly as it did.
        var attendees = request.Attendees.Count > 0
            ? request.Attendees
            : [new AttendeeDetails(null, null, null, null, null, null)];

        // Rule 4 and Rule 5's replacement both live inside this one lock: the event row stays
        // locked from here until the commit below, so no other registration for it - self or
        // friends, this caller or another - can slip a ticket in between either count and the
        // insert (ADR-0306).
        await using var @lock = await rowLock.OnEventAsync(request.EventId, cancellationToken);

        var @event = await context.Events
            .AsNoTracking()
            .Include(e => e.Category)
            // The venue comes back with it because the ticket this returns carries where to go,
            // and a participant who has just registered should not have to open a second screen
            // to find out.
            .Include(e => e.Venue)
            .Include(e => e.RequiredFields)
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.EventId);

        // Rules 1 and 8 - a draft a participant should never have seen is refused the same
        // way a closed registration window is, rather than confirming the event exists.
        if (!EventRules.IsRegistrationOpen(@event, clock.UtcNow))
        {
            throw RegistrationConflicts.ForEvent(
                @event.Id, "Registration is not open for this event.");
        }

        // ADR-0020 §3 / ADR-0307: a free event registers exactly as it always has. A priced
        // one does not fall back to this endpoint - it has nothing to fall back to until
        // checkout (#108/#110) exists, and letting it through here would hand out for free
        // what the event asks a price for.
        if (@event.Price > 0)
        {
            throw RegistrationConflicts.ForEvent(
                @event.Id,
                "This event is not free. Buy a ticket from checkout.",
                TicketErrorCodes.EventNotFree);
        }

        // ADR-0022: nationality and the ID number are asked for only when this event's own
        // selection asks for them. Every other field this event might require is already
        // enforced client-side by the attendee form (#78) and is not re-checked here - this is
        // specifically the pair AttendeeDetails' own doc comment says nothing downstream was
        // checking. First party member found missing one is the one refused with, matching how
        // the rest of this handler reports the first problem it finds rather than every one.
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

        // Rule 5's replacement: at most ten tickets per person per event, counting only seats
        // still held. Checked before capacity, the same ordering the old single-ticket rule
        // used, so a participant already at the cap is told that rather than that the event
        // is full.
        var existingActiveForUser = await context.Tickets
            .CountAsync(
                ticket => ticket.EventId == request.EventId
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
            .Where(ticket => ticket.EventId == request.EventId && ticket.Status != TicketStatus.Cancelled)
            .CountAsync(cancellationToken);

        if (!TicketRules.HasSeatsLeftForParty(@event.Capacity, occupiedSeats, attendees.Count))
        {
            var availableSeats = @event.Capacity - occupiedSeats;

            // register-button.ts string-matches this exact message (FULLY_BOOKED_DETAIL) to
            // decide whether to offer the waitlist - reword it and the offer silently stops
            // appearing. The shortfall case below is new and carries its own code instead,
            // since "fully booked" would be misleading when three of five seats exist.
            if (availableSeats <= 0)
            {
                throw RegistrationConflicts.ForEvent(@event.Id, "This event is fully booked.");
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
                context, ticketNumberGenerator, request.EventId, userId, clock.UtcNow, cancellationToken,
                attendee, pricePaid: @event.Price));
        }

        await context.SaveChangesAsync(cancellationToken);
        await @lock.CommitAsync(cancellationToken);

        // One row per ticket, matching how a single registration was always recorded - not
        // one combined "party registered" entry.
        foreach (var ticket in tickets)
        {
            // A ticket cannot be un-issued through the API - cancelling leaves a Cancelled
            // row, not a deleted one - so this is the only record of who claimed the seat and
            // when. Never the attendee payload itself (ADR-0019 decision 5) - Record only ever
            // takes an entity name and id, never field values, so there is nothing here that
            // could carry the ID number even by accident.
            auditTrail.Record("TicketRegistered", nameof(Ticket), ticket.Id);
        }

        // After the commit, not before it (ADR-0308) - a participant told "you have a ticket"
        // by an email that then rolled back with the transaction would be worse than no email
        // at all. Every ticket from this call goes in the one email, not one per ticket -
        // BuildForRegistration takes the whole party (ADR-0306) for exactly this call.
        await emailSender.SendAsync(
            TicketConfirmationEmail.BuildForRegistration(
                registrant.Email, registrant.Name, @event.Title,
                tickets.Select(ticket => (ticket.Id, ticket.TicketNumber)).ToList(), appUrls),
            cancellationToken);

        // registrant.Name (fetched above for the profile gate) is the fallback for a ticket
        // with no snapshotted name - an attendee who was never asked (an old caller sending
        // no attendees, or a promoted waitlist entry).
        return tickets
            .Select(ticket => new TicketDetailsDto(
                ticket.Id,
                ticket.EventId,
                @event.Title,
                @event.StartDate,
                @event.Category!.Name,
                @event.Category!.Slug,
                @event.ImageUrl,
                @event.Venue!.Name,
                @event.Venue!.Address,
                @event.Venue!.City,
                ticket.TicketNumber,
                AttendeeNaming.Resolve(ticket.AttendeeFirstName, ticket.AttendeeSurname, registrant.Name),
                ticket.AttendeeDateOfBirth,
                ticket.AttendeeGender,
                ticket.AttendeeNationality,
                AttendeeIdentityMasking.MaskLast4(ticket.AttendeeIdNumber),
                qrCodeGenerator.ToPngDataUri(ticket.QrToken),
                ticket.Status,
                ticket.CreatedDate,
                ticket.PricePaid,
                ticket.PurchaseId))
            .ToList();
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
}
