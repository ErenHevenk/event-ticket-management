using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EventTicket.Infrastructure.RealTime;

/// <summary>
/// The live dashboard connection. Clients subscribe per event, so a busy conference does
/// not push its counters at everybody watching a different one.
/// </summary>
[Authorize]
public sealed class EventHub : Hub
{
    /// <summary>Server-to-client method names. The Angular client imports the same strings.</summary>
    public const string DashboardUpdated = "DashboardUpdated";
    public const string CheckInRecorded = "CheckInRecorded";

    public static string GroupFor(Guid eventId) => $"event-{eventId}";

    public Task JoinEventGroup(Guid eventId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(eventId));

    public Task LeaveEventGroup(Guid eventId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(eventId));
}
