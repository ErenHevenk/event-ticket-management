using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Waitlist.Dtos;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Waitlist.Queries.GetMyWaitlistEntries;

public sealed class GetMyWaitlistEntriesQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetMyWaitlistEntriesQuery, IReadOnlyCollection<WaitlistEntryDto>>
{
    public async Task<IReadOnlyCollection<WaitlistEntryDto>> Handle(
        GetMyWaitlistEntriesQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        return await context.WaitlistEntries
            .AsNoTracking()
            // Same hide as the catalogue: a cancelled event is not a queue the caller can
            // still stand in.
            .Where(entry => entry.UserId == userId && entry.Event!.Status != EventStatus.Cancelled)
            .OrderByDescending(entry => entry.CreatedDate)
            .Select(entry => new WaitlistEntryDto(
                entry.EventId,
                entry.Event!.Title,
                entry.Event!.StartDate,
                context.WaitlistEntries.Count(
                    other => other.EventId == entry.EventId && other.CreatedDate < entry.CreatedDate) + 1,
                entry.CreatedDate))
            .ToListAsync(cancellationToken);
    }
}
