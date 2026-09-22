using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardRevenue;

public sealed class GetEventDashboardRevenueQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ITicketRevenueSource revenue)
    : IRequestHandler<GetEventDashboardRevenueQuery, EventDashboardRevenueDto>
{
    public async Task<EventDashboardRevenueDto> Handle(
        GetEventDashboardRevenueQuery request,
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

        // OccupiesSeat is a C# rule, not a SQL filter — the same grouping
        // EventDashboardComposer already uses for issued seats.
        var occupying = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == request.EventId)
            .GroupBy(ticket => ticket.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var sold = occupying
            .Where(bucket => TicketRules.OccupiesSeat(bucket.Status))
            .Sum(bucket => bucket.Count);

        var gross = await revenue.SumPaidForEventAsync(request.EventId, cancellationToken);

        return new EventDashboardRevenueDto(@event.Id, sold, gross);
    }
}
