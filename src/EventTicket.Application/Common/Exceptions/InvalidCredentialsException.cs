namespace EventTicket.Application.Common.Exceptions;

/// <summary>
/// The caller attempted to authenticate and failed: a wrong password, an unregistered
/// email, or a refresh token that is unknown, expired or already used.
///
/// Distinct from <see cref="UnauthorizedAccessException"/>, which the rest of the
/// application throws to mean "there is no signed-in user at all" - this means an
/// authentication attempt was made and did not check out, which needs its own message.
/// Mapped to 401.
/// </summary>
public sealed class InvalidCredentialsException(string message) : Exception(message);
