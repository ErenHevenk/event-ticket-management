namespace EventTicket.Application.Common.Exceptions;

/// <summary>
/// The request is well formed but collides with the current state of the system: a sold-out
/// event, a second registration, a ticket already scanned. Mapped to 409.
/// </summary>
public sealed class ConflictException(string message, string? errorCode = null) : Exception(message)
{
    /// <summary>
    /// A stable machine-readable reason, when the caller has to branch on why it was
    /// refused (a door scanner playing a different sound for "already used" vs "cancelled").
    /// Absent on conflicts that only need the message.
    /// </summary>
    public string? ErrorCode { get; } = errorCode;
}
