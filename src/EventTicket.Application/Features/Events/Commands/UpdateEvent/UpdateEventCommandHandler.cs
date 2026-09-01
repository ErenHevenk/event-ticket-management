using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Commands.UpdateEvent;

public sealed class UpdateEventCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IVenueScheduleLock venueLock)
    : IRequestHandler<UpdateEventCommand, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .SingleOrDefaultAsync(e => e.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.Id);

        // Rule 11.
        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only manage your own events.");
        }

        if (!EventRules.IsEditable(@event.Status))
        {
            throw new ConflictException($"A {@event.Status} event cannot be edited.");
        }

        // An event that holds its room can move within it or into another one, and that move
        // is a claim like publishing is. A draft holds nothing, so an edit to one has nothing
        // to serialize against and opens no transaction. See ADR-0203.
        await using var claim = EventRules.HoldsTheVenue(@event.Status)
            ? await venueLock.AcquireAsync(request.VenueId, cancellationToken)
            : null;

        var venue = await context.Venues
            .AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == request.VenueId, cancellationToken)
            ?? throw new NotFoundException(nameof(Venue), request.VenueId);

        var categoryExists = await context.Categories
            .AsNoTracking()
            .AnyAsync(c => c.Id == request.CategoryId, cancellationToken);

        if (!categoryExists)
        {
            throw new NotFoundException(nameof(Category), request.CategoryId);
        }

        // Rule 3.
        if (!EventRules.FitsInVenue(request.Capacity, venue.Capacity))
        {
            throw new ConflictException(
                $"{venue.Name} holds {venue.Capacity} people, so an event for {request.Capacity} does not fit in it.");
        }

        // Seats that are held, not rows that exist: a cancelled ticket gave its seat back,
        // so it must not keep the capacity up. Tickets are Intern 3's table and this only
        // reads it.
        var seatsAlreadyHeld = await context.Tickets
            .AsNoTracking()
            .CountAsync(
                ticket => ticket.EventId == @event.Id
                    && (ticket.Status == TicketStatus.Active || ticket.Status == TicketStatus.CheckedIn),
                cancellationToken);

        if (!EventRules.CanResizeTo(request.Capacity, seatsAlreadyHeld))
        {
            throw new ConflictException(
                $"{seatsAlreadyHeld} tickets are already held for this event, " +
                $"so its capacity cannot be reduced to {request.Capacity}.");
        }

        var conflict = await VenueAvailability.FindConflictAsync(
            context, request.VenueId, request.StartDate, request.EndDate,
            excludingEventId: @event.Id, cancellationToken);

        if (conflict is not null)
        {
            throw new ConflictException(
                $"{venue.Name} is already taken by '{conflict.Title}' from " +
                $"{conflict.StartDate:u} to {conflict.EndDate:u}.");
        }

        @event.VenueId = request.VenueId;
        @event.CategoryId = request.CategoryId;
        @event.Title = request.Title.Trim();
        @event.Description = Cleaned(request.Description);
        @event.ImageUrl = Cleaned(request.ImageUrl);
        @event.StartDate = request.StartDate;
        @event.EndDate = request.EndDate;
        @event.RegistrationStartDate = request.RegistrationStartDate;
        @event.RegistrationEndDate = request.RegistrationEndDate;
        @event.Capacity = request.Capacity;

        await context.SaveChangesAsync(cancellationToken);

        if (claim is not null)
        {
            await claim.CommitAsync(cancellationToken);
        }

        return await context.Events
            .AsNoTracking()
            .Where(e => e.Id == @event.Id)
            .Select(EventProjections.ToDetail)
            .SingleAsync(cancellationToken);
    }

    private static string? Cleaned(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
