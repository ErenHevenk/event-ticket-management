namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Application's view of the live dashboard feed. Infrastructure implements it over
/// SignalR; Application never references a hub type, so a handler stays testable and the
/// transport can change without touching business code.
/// </summary>
public interface IEventNotifier
{
    /// <summary>Pushes refreshed counters to everyone watching one event's dashboard.</summary>
    Task DashboardUpdatedAsync(Guid eventId, object payload, CancellationToken cancellationToken = default);

    /// <summary>Appends one admission to the live check-in stream of an event.</summary>
    Task CheckInRecordedAsync(Guid eventId, object payload, CancellationToken cancellationToken = default);
}
