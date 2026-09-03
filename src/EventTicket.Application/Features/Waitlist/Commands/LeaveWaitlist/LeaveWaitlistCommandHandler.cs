using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Waitlist.Commands.LeaveWaitlist;

public sealed class LeaveWaitlistCommandHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<LeaveWaitlistCommand>
{
    public async Task Handle(LeaveWaitlistCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var entry = await context.WaitlistEntries
            .SingleOrDefaultAsync(
                entry => entry.EventId == request.EventId && entry.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundException(nameof(WaitlistEntry), request.EventId);

        context.WaitlistEntries.Remove(entry);
        await context.SaveChangesAsync(cancellationToken);
    }
}
