namespace EventTicket.Domain.Common;

/// <summary>
/// Every persisted entity carries a sequential UUID primary key.
/// Guid.CreateVersion7 is time-ordered, so inserts stay at the right-hand edge of the
/// index instead of scattering across it the way random v4 GUIDs do.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
}
