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
        // for a ticket with no snapshotted attendee name, below, and it is also the only
        // place the caller's own profile may be read for a deferred field (#155/#156).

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
        // nationality for the same reason. Checked inside TicketRegistrar, once the event
        // (and its selection) is known, against what was submitted for each attendee - or,
        // for the caller's own synthesized entry only, against what their profile already
        // holds (#155/#156, below).

        // An absent or empty list means exactly one, unattributed ticket - what registration
        // did before attendee details existed, so a caller that has not been updated to send
        // any keeps working exactly as it did. Also the only case #155/#156's profile fallback
        // applies to - see the boundary this draws below, once the event's selection is known.
        var callerIsRegisteringThemselvesUnattributed = request.Attendees.Count == 0;

        var attendees = callerIsRegisteringThemselvesUnattributed
            ? [new AttendeeDetails(null, null, null, null, null, null)]
            : request.Attendees;

        // Rule 4 and Rule 5's replacement both live inside this one lock: the event row stays
        // locked from here until the commit below, so no other registration for it - self or
        // friends, this caller or another - can slip a ticket in between either count and the
        // insert (ADR-0306).
        await using var @lock = await rowLock.OnEventAsync(request.EventId, cancellationToken);

        var @event = await TicketRegistrar.LoadEventAsync(context, request.EventId, cancellationToken);

        // ADR-0020 §3 / ADR-0307: a free event registers exactly as it always has. A priced
        // one does not fall back to this endpoint - it has nothing to fall back to until
        // checkout (#108/#110) exists, and letting it through here would hand out for free
        // what the event asks a price for. Checked before the shared line rules below, which
        // know nothing about price and would happily validate a paid event's capacity for
        // free registration to then hand out.
        if (@event.Price > 0)
        {
            throw RegistrationConflicts.ForEvent(
                @event.Id,
                "This event is not free. Buy a ticket from checkout.",
                TicketErrorCodes.EventNotFree);
        }

        // #155/#156: a participant whose profile already holds what this event asks for was
        // being told to go and add it. The caller's synthesized entry - and only that one - is
        // filled in from their own profile before the shared checks below run.
        //
        // Two boundaries, and both matter more than the fix itself:
        //
        // Only the entry the caller did not send. That one is by definition the caller
        // registering themselves, the single case where "the caller's profile" and "this
        // attendee" are known to be the same person. An entry that *was* sent may be a friend,
        // who has no profile to read - which is why #78 exists - and borrowing the caller's
        // identity number for somebody else's ticket is the mistake this boundary makes
        // impossible. A caller who sends themselves explicitly is sending, and is treated as
        // such; nothing here can tell which member of a sent party is the account holder.
        //
        // Only the fields this event actually asked for. Copying the profile wholesale would
        // put an identity number on a ticket for an event that never asked, which is precisely
        // what ADR-0019 §5 forbids - not collected, never stored, the organizer's selection the
        // only thing that causes anyone to be asked.
        //
        // ForSelf stays here rather than inside TicketRegistrar: checkout's own line validator
        // guarantees a quantity of at least one, so a checkout line can never reach that shared
        // code with an empty attendee list - the branch is unreachable there, not merely
        // unreached today, and TicketRegistrar has no reason to know about a registrant at all.
        var deferredFields = @event.RequiredFields
            .Select(required => required.Field)
            .Where(field => field is AttendeeField.Nationality or AttendeeField.IdNumber)
            .ToList();

        if (callerIsRegisteringThemselvesUnattributed && deferredFields.Count > 0)
        {
            attendees = [ForSelf(registrant, deferredFields)];
        }

        // The window, ADR-0022's deferred fields, the personal cap and remaining capacity -
        // shared with checkout (#108) so the two callers cannot drift into two different
        // answers for the same event. See TicketRegistrar's own doc comment.
        var tickets = await TicketRegistrar.ValidateAndIssueAsync(
            context, ticketNumberGenerator, @event, userId, attendees, clock.UtcNow,
            pricePaid: @event.Price, purchaseId: null, cancellationToken);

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
                // Smallest change that keeps this compiling after the rename. Which of the two
                // photographs belongs on a ticket is Intern 3's call (#198), not this pull
                // request's - so it stays bound to what it read before, now called the cover.
                @event.CoverImageUrl,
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

    /// <summary>
    /// The caller's own unattributed entry, carrying the deferred fields
    /// <paramref name="requiredFields"/> names and nothing else (#155/#156).
    ///
    /// Built rather than merged: the entry this replaces is the synthesized all-null one, so
    /// there is nothing to preserve, and a "fill the gaps" version would carry two branches
    /// that no caller can reach. Only ever called for an entry the caller did not send, and
    /// only ever with the fields this event asked for - the call site says why both of those
    /// are load-bearing.
    ///
    /// Name, date of birth and gender stay null exactly as before: the name already falls back
    /// at read time through <see cref="AttendeeNaming.Resolve"/>, and nothing on this path asks
    /// for the other two.
    /// </summary>
    private static AttendeeDetails ForSelf(
        User registrant, IReadOnlyList<AttendeeField> requiredFields) =>
        new(null,
            null,
            null,
            null,
            requiredFields.Contains(AttendeeField.Nationality) ? registrant.Nationality : null,
            requiredFields.Contains(AttendeeField.IdNumber) ? registrant.NationalIdNumber : null);
}
