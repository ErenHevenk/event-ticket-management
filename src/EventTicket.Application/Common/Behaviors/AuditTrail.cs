using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Application.Common.Behaviors;

/// <summary>One <see cref="IAuditTrail.Record"/> call, held until the request finishes.</summary>
public sealed record AuditEntry(string Action, string EntityName, Guid? EntityId, Guid? ActorUserId);

/// <summary>
/// The scoped, in-memory implementation of <see cref="IAuditTrail"/>. A handler calls
/// <see cref="Record"/>; nothing is written anywhere until <c>AuditLoggingBehavior</c> reads
/// <see cref="Entries"/> back out once the handler has returned. Registered once per request,
/// so a handler and the behavior wrapping it always see the same list.
/// </summary>
public sealed class AuditTrail : IAuditTrail
{
    private readonly List<AuditEntry> entries = [];

    public IReadOnlyList<AuditEntry> Entries => entries;

    public void Record(string action, string entityName, Guid? entityId, Guid? actorUserId = null) =>
        entries.Add(new AuditEntry(action, entityName, entityId, actorUserId));
}
