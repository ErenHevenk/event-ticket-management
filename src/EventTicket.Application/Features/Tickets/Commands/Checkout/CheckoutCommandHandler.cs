using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Commands.Checkout;

/// <summary>
/// Buys every line of an order at once, all or none (ADR-0020 §5, #108) - the paid twin of
/// <c>RegisterForEventCommandHandler</c>, sharing its window/deferred-fields/cap/capacity
/// rules through <c>TicketRegistrar</c> rather than re-deciding them.
///
/// <para>
/// <b>One lock, every event in the order, not one lock per line.</b> A second
/// <see cref="IRowLock.OnEventAsync"/> on the same <c>DbContext</c> cannot open a second
/// transaction underneath the first, and locking lines one at a time as they are reached would
/// let two checkouts sharing two events take the locks in opposite orders and deadlock.
/// <see cref="IRowLock.OnEventsAsync"/> takes every lock at once, in id order, before any line
/// is even loaded.
/// </para>
///
/// <para>
/// <b>Lines are evaluated in that same locked order, not the order the request listed them
/// in.</b> Which line "goes first" when two fail is otherwise a fact about what the client
/// happened to send, not about the order itself - and it would make the first-failing-line
/// error non-deterministic between two logically identical requests that merely listed their
/// lines differently.
/// </para>
///
/// <para>
/// <b>Nothing is saved until every line has validated and staged its tickets.</b>
/// <c>TicketRegistrar.ValidateAndIssueAsync</c> throws before writing anything if a line
/// fails, and this handler calls <c>SaveChangesAsync</c> exactly once, after the last line -
/// so a failure on line three leaves lines one and two staged only in memory, never reaching
/// the database, which is what "all or none" has to mean.
/// </para>
/// </summary>
public sealed class CheckoutCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    IRowLock rowLock,
    IQrCodeGenerator qrCodeGenerator,
    ITicketNumberGenerator ticketNumberGenerator,
    IAuditTrail auditTrail,
    IEmailSender emailSender,
    IAppUrlProvider appUrls,
    ICaptchaVerifier captchaVerifier)
    : IRequestHandler<CheckoutCommand, IReadOnlyList<TicketDetailsDto>>
{
    public async Task<IReadOnlyList<TicketDetailsDto>> Handle(
        CheckoutCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // ADR-0311: a seam for a real provider under suspicious traffic, not a live check
        // today - the only registered ICaptchaVerifier always answers true, so this line
        // provably does not change today's behaviour for any caller.
        if (!await captchaVerifier.VerifyAsync(request.CaptchaToken, cancellationToken))
        {
            throw new ConflictException(
                "Verification failed. Please try again.", TicketErrorCodes.CaptchaVerificationFailed);
        }

        // #76's gate, the same one registration checks - a fact about the caller, not about
        // any one line, so it costs nothing to refuse before a lock is even taken.
        var registrant = await context.Users
            .AsNoTracking()
            .SingleAsync(user => user.Id == userId, cancellationToken);

        if (!ProfileRules.IsComplete(registrant))
        {
            throw new ConflictException("Complete your profile before registering for an event.");
        }

        // The validator already refused a request with the same event on two lines, so this
        // is exactly the set the caller asked for - Distinct() only guards the invariant, it
        // never has anything to remove.
        var eventIds = request.Lines
            .Select(line => line.EventId)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        await using var @lock = await rowLock.OnEventsAsync(eventIds, cancellationToken);

        var purchaseId = Guid.CreateVersion7();
        var issued = new List<(Event Event, IReadOnlyList<Ticket> Tickets)>(eventIds.Count);

        // Evaluated in the locked order, not request.Lines' own order - see this class's doc
        // comment on why. IsFullyBooked and every other refusal below still names the right
        // event; only the order two different refusals could be found in changes.
        foreach (var eventId in eventIds)
        {
            var line = request.Lines.Single(l => l.EventId == eventId);
            var @event = await TicketRegistrar.LoadEventAsync(context, eventId, cancellationToken);

            // #155: the entry the order marks as the caller's own - and only that one - has the
            // deferred fields this event asks for taken from their profile where it left them
            // empty. The same rule registration applies to its unattributed entry (SelfAttendee);
            // checkout needs the mark because every entry here is a sent one, and a sent entry
            // nobody marked may be a friend. Done before TicketRegistrar, which checks what it is
            // given and has no reason to know whose profile any of it came from.
            var attendees = line.Attendees;
            if (line.SelfIndex is { } selfIndex)
            {
                var withOwnEntryFilled = line.Attendees.ToArray();
                withOwnEntryFilled[selfIndex] = SelfAttendee.FillFromProfile(
                    withOwnEntryFilled[selfIndex], registrant, SelfAttendee.DeferredFieldsAskedFor(@event));
                attendees = withOwnEntryFilled;
            }

            var tickets = await TicketRegistrar.ValidateAndIssueAsync(
                context, ticketNumberGenerator, @event, userId, attendees, clock.UtcNow,
                pricePaid: @event.Price, purchaseId, cancellationToken);

            issued.Add((@event, tickets));
        }

        // Every line just became tickets, so the matching cart line needs to shrink by exactly
        // how many - not vanish outright. Nothing enforces that a line's quantity matches how
        // many attendees this order actually sent for it: the screen builds one attendee form
        // per unit of quantity, but that screen is unbuilt and this endpoint is reachable
        // without it, the same reasoning already applied two lines up about a cart line for an
        // event the order never mentioned. Scoped to this order's events only for the same
        // reason. A line bought in full - the ordinary case - is removed rather than left
        // sitting at zero, since nothing else in the cart ever shows a zero-quantity row.
        var spentCartLines = await context.CartItems
            .Where(item => item.UserId == userId && eventIds.Contains(item.EventId))
            .ToListAsync(cancellationToken);

        foreach (var cartLine in spentCartLines)
        {
            var boughtForThisEvent = issued
                .Where(line => line.Event.Id == cartLine.EventId)
                .Sum(line => line.Tickets.Count);

            if (boughtForThisEvent >= cartLine.Quantity)
            {
                context.CartItems.Remove(cartLine);
            }
            else
            {
                cartLine.Quantity -= boughtForThisEvent;
                cartLine.UpdatedDate = clock.UtcNow;
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await @lock.CommitAsync(cancellationToken);

        var allTickets = issued.SelectMany(line => line.Tickets).ToList();

        // One row per ticket, matching registration - not one entry per line and not one for
        // the whole order.
        foreach (var ticket in allTickets)
        {
            auditTrail.Record("TicketRegistered", nameof(Ticket), ticket.Id);
        }

        // One email per event, after the commit and not before it (ADR-0308) - a checkout
        // spanning three events is three separate things to show up at, and
        // BuildForRegistration is already shaped around one event's title and the tickets
        // that belong to it. Sent in the same locked order the lines were validated in, which
        // is deterministic but otherwise not meaningful - nothing here depends on the order
        // the emails arrive in.
        foreach (var (@event, tickets) in issued)
        {
            await emailSender.SendAsync(
                TicketConfirmationEmail.BuildForRegistration(
                    registrant.Email, registrant.Name, @event.Title,
                    tickets.Select(ticket => (ticket.Id, ticket.TicketNumber)).ToList(), appUrls),
                cancellationToken);
        }

        return issued
            .SelectMany(line => line.Tickets.Select(ticket => new TicketDetailsDto(
                ticket.Id,
                ticket.EventId,
                line.Event.Title,
                line.Event.StartDate,
                line.Event.Category!.Name,
                line.Event.Category!.Slug,
                // The cover, not the poster - see TicketDetailsDto.EventCoverImageUrl (#198).
                line.Event.CoverImageUrl,
                line.Event.Venue!.Name,
                line.Event.Venue!.Address,
                line.Event.Venue!.City,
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
                ticket.PurchaseId)))
            .ToList();
    }
}
