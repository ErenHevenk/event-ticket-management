namespace EventTicket.Application.Common.Exceptions;

/// <summary>
/// The request is well formed but collides with the current state of the system: a sold-out
/// event, a second registration, a ticket already scanned. Mapped to 409.
/// </summary>
public sealed class ConflictException(string message) : Exception(message);
