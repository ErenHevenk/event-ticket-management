using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Waitlist.Dtos;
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
            .Where(entry => entry.UserId == userId)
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
