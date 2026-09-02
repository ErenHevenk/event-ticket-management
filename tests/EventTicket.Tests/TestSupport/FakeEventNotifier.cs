using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// Records the payloads a handler asked to broadcast, so a test can assert both that a
/// successful check-in notified the dashboard and that a refused one did not.
/// </summary>
public sealed class FakeEventNotifier : IEventNotifier
{
    public List<(Guid EventId, object Payload)> DashboardUpdates { get; } = [];

    public List<(Guid EventId, object Payload)> RecordedCheckIns { get; } = [];

    public Task DashboardUpdatedAsync(
        Guid eventId,
        object payload,
        CancellationToken cancellationToken = default)
    {
        DashboardUpdates.Add((eventId, payload));
        return Task.CompletedTask;
    }

    public Task CheckInRecordedAsync(
        Guid eventId,
        object payload,
        CancellationToken cancellationToken = default)
    {
        RecordedCheckIns.Add((eventId, payload));
        return Task.CompletedTask;
    }
}
