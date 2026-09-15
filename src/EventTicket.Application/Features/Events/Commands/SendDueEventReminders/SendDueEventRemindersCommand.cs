using MediatR;

namespace EventTicket.Application.Features.Events.Commands.SendDueEventReminders;

/// <summary>
/// Sends every event reminder that is due right now and has not gone out yet (ADR-0213).
///
/// Nobody calls this over HTTP. The scheduler in Infrastructure sends it on a timer, with the
/// lead time it was configured with, and it answers how many reminders it claimed.
/// </summary>
public sealed record SendDueEventRemindersCommand(TimeSpan LeadTime) : IRequest<int>;
