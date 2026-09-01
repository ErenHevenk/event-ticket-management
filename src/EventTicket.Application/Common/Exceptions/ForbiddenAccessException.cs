namespace EventTicket.Application.Common.Exceptions;

/// <summary>
/// The caller is authenticated but not entitled to this particular row - an organizer
/// reaching for somebody else's event, for instance. Mapped to 403.
/// </summary>
public sealed class ForbiddenAccessException(string message) : Exception(message);
