using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Commands.CreateEvent;

public sealed class CreateEventCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<CreateEventCommand, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        var organizerId = currentUser.RequireUserId();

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

        // Rule 3 is written as a bar on publishing, and it is checked again there. It is
        // checked here as well so an organizer is told now, rather than filling in a whole
        // draft that can never leave Draft.
        if (!EventRules.FitsInVenue(request.Capacity, venue.Capacity))
        {
            throw new ConflictException(
                $"{venue.Name} holds {venue.Capacity} people, so an event for {request.Capacity} does not fit in it.");
        }

        var conflict = await VenueAvailability.FindConflictAsync(
            context, request.VenueId, request.StartDate, request.EndDate,
            excludingEventId: null, cancellationToken);

        if (conflict is not null)
        {
            throw new ConflictException(
                $"{venue.Name} is already taken by '{conflict.Title}' from " +
                $"{conflict.StartDate:u} to {conflict.EndDate:u}.");
        }

        var @event = new Event
        {
            OrganizerId = organizerId,
            VenueId = request.VenueId,
            CategoryId = request.CategoryId,
            Title = request.Title.Trim(),
            Description = Cleaned(request.Description),
            CoverImageUrl = Trimmed(request.CoverImageUrl),
            PosterImageUrl = Trimmed(request.PosterImageUrl),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            RegistrationStartDate = request.RegistrationStartDate,
            RegistrationEndDate = request.RegistrationEndDate,
            Capacity = request.Capacity,
            Price = request.Price,
            Status = EventStatus.Draft,
            CreatedDate = clock.UtcNow,
            RequiredFields = [.. AttendeeFieldRules
                .Normalize(request.RequiredAttendeeFields)
                .Select(field => new EventRequiredField { Field = field })]
        };

        context.Events.Add(@event);
        await context.SaveChangesAsync(cancellationToken);

        return await context.Events
            .AsNoTracking()
            .Where(e => e.Id == @event.Id)
            .Select(EventProjections.ToDetail)
            .SingleAsync(cancellationToken);
    }

    private static string? Cleaned(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// The required counterpart of <see cref="Cleaned"/>. Cleaned turns a blank into null,
    /// which is right for an optional field and wrong for a required one - the validator has
    /// already refused a blank photograph with a 400, so there is nothing here to turn into
    /// null and the column stays NOT NULL (ADR-0212).
    /// </summary>
    private static string Trimmed(string value) => value.Trim();
}
