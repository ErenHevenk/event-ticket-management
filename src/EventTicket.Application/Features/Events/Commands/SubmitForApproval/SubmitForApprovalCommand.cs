using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.SubmitForApproval;

/// <summary>
/// Takes an event out of Draft and puts it in front of an Admin. Nothing is public yet -
/// approving is what does that (ADR-0016) - but this is the moment the event claims its
/// venue, so it is the moment every condition about the venue is decided (ADR-0206).
/// </summary>
public sealed record SubmitForApprovalCommand(Guid Id) : IRequest<EventDetailDto>;
