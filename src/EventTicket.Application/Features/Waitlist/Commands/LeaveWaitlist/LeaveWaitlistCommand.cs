using MediatR;

namespace EventTicket.Application.Features.Waitlist.Commands.LeaveWaitlist;

/// <summary>Gives up a waitlist seat. The caller's own entry, taken from the bearer token.</summary>
public sealed record LeaveWaitlistCommand(Guid EventId) : IRequest;
