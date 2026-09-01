using EventTicket.Application.Common.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace EventTicket.Infrastructure.RealTime;

/// <summary>
/// Pushes dashboard updates over SignalR.
///
/// A broadcast that fails is logged and swallowed on purpose: the check-in it describes is
/// already committed, and a dropped socket must not turn a successful admission into an
/// error at the door. The dashboard catches up on its next refresh.
/// </summary>
public sealed class SignalREventNotifier(
    IHubContext<EventHub> hubContext,
    ILogger<SignalREventNotifier> logger) : IEventNotifier
{
    public Task DashboardUpdatedAsync(Guid eventId, object payload, CancellationToken cancellationToken = default) =>
        SendAsync(eventId, EventHub.DashboardUpdated, payload, cancellationToken);

    public Task CheckInRecordedAsync(Guid eventId, object payload, CancellationToken cancellationToken = default) =>
        SendAsync(eventId, EventHub.CheckInRecorded, payload, cancellationToken);

    private async Task SendAsync(Guid eventId, string method, object payload, CancellationToken cancellationToken)
    {
        try
        {
            await hubContext.Clients
                .Group(EventHub.GroupFor(eventId))
                .SendAsync(method, payload, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Could not broadcast {Method} for event {EventId}; the write itself succeeded.",
                method,
                eventId);
        }
    }
}
