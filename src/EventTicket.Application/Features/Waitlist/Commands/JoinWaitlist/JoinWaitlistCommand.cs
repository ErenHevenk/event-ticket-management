using EventTicket.Application.Features.Waitlist.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Waitlist.Commands.JoinWaitlist;

/// <summary>
/// A participant joins the waitlist for a full event. The participant is taken from the
/// bearer token, never from the request body, so nobody can join on somebody else's behalf.
/// </summary>
public sealed record JoinWaitlistCommand(Guid EventId) : IRequest<WaitlistEntryDto>;
