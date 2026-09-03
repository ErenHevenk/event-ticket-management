using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CheckInEntity = EventTicket.Domain.Entities.CheckIn;

namespace EventTicket.Application.Features.CheckIn.Commands.ValidateAndCheckIn;

public sealed class ValidateAndCheckInCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    IEventNotifier notifier,
    IAuditTrail auditTrail)
    : IRequestHandler<ValidateAndCheckInCommand, CheckInResultDto>
{
    public async Task<CheckInResultDto> Handle(
        ValidateAndCheckInCommand request,
        CancellationToken cancellationToken)
    {
        var staffId = currentUser.RequireUserId();

        if (currentUser.Role is not UserRole.Staff and not UserRole.Admin)
        {
            throw new ForbiddenAccessException("Only staff can check a ticket in.");
        }

        var code = request.QrToken.Trim();

        var ticket = await context.Tickets
            .Include(t => t.Event)
            .Include(t => t.User)
            .SingleOrDefaultAsync(
                t => t.QrToken == code || t.TicketNumber == code,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Ticket), code);

        var @event = ticket.Event
            ?? throw new NotFoundException(nameof(Event), ticket.EventId);

        var participant = ticket.User
            ?? throw new NotFoundException(nameof(User), ticket.UserId);

        if (!EventRules.AllowsCheckIn(@event.Status))
        {
            throw new ConflictException(
                $"This event is {@event.Status}, so the door is not open.",
                CheckInErrorCodes.EventNotAdmitting);
        }

        if (!TicketRules.CanBeCheckedIn(ticket.Status))
        {
            if (ticket.Status is TicketStatus.Cancelled)
            {
                throw new ConflictException(
                    "This ticket has been cancelled and cannot be checked in.",
                    CheckInErrorCodes.TicketCancelled);
            }

            throw new ConflictException(
                "This ticket has already been checked in.",
                CheckInErrorCodes.TicketAlreadyCheckedIn);
        }

        var checkIn = new CheckInEntity
        {
            TicketId = ticket.Id,
            CheckedInBy = staffId,
            CheckedInDate = clock.UtcNow
        };

        ticket.Status = TicketStatus.CheckedIn;
        context.CheckIns.Add(checkIn);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (CheckInPersistenceConflicts.MapDoubleScanRace(ex) is { } conflict)
        {
            throw conflict;
        }

        auditTrail.Record("TicketCheckedIn", nameof(Domain.Entities.CheckIn), checkIn.Id);

        var result = new CheckInResultDto(
            checkIn.Id,
            ticket.Id,
            @event.Id,
            @event.Title,
            ticket.TicketNumber,
            participant.Name,
            checkIn.CheckedInDate);

        await BroadcastAsync(@event, result, cancellationToken);

        return result;
    }

    private async Task BroadcastAsync(
        Event @event,
        CheckInResultDto result,
        CancellationToken cancellationToken)
    {
        // The admission is already committed. A dashboard that cannot be reached must not
        // turn a successful door scan into an error at the gate; the notifier also swallows
        // transport failures, and this catch covers composing the counters.
        try
        {
            var metrics = await EventDashboardComposer.ComposeAsync(context, @event, cancellationToken);

            await notifier.DashboardUpdatedAsync(@event.Id, metrics, cancellationToken);
            await notifier.CheckInRecordedAsync(
                @event.Id,
                new CheckInRecordedDto(
                    result.Id,
                    result.EventId,
                    result.ParticipantName,
                    result.TicketNumber,
                    result.CheckedInDate),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Intentionally empty: the write succeeded.
        }
    }
}
