using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardDistributions;

public sealed class GetEventDashboardDistributionsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAttendeeDistributionSource source,
    IDateTimeProvider clock)
    : IRequestHandler<GetEventDashboardDistributionsQuery, EventDashboardDistributionsDto>
{
    public async Task<EventDashboardDistributionsDto> Handle(
        GetEventDashboardDistributionsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);

        if (!EventRules.IsOnTheBoard(@event.Status))
        {
            throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);
        }

        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only read the dashboard for your own events.");
        }

        var input = await source.GetAsync(request.EventId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var charts = AttendeeDistributionAggregator.Aggregate(input, today);

        return new EventDashboardDistributionsDto(@event.Id, charts);
    }
}
