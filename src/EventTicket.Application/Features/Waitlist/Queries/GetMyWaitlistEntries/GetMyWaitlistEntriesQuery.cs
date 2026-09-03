using EventTicket.Application.Features.Waitlist.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Waitlist.Queries.GetMyWaitlistEntries;

/// <summary>Every waitlist the caller is on, newest join first.</summary>
public sealed record GetMyWaitlistEntriesQuery : IRequest<IReadOnlyCollection<WaitlistEntryDto>>;
