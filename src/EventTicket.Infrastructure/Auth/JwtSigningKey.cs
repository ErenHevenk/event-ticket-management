namespace EventTicket.Infrastructure.Auth;

/// <summary>
/// The one signing key, computed once in Program.cs and registered as a singleton so the
/// validating side (JwtBearer) and the issuing side (<see cref="JwtTokenService"/>) always
/// agree - including in development, where a missing Jwt:Key falls back to a random value
/// for the process lifetime. Resolving that fallback twice, independently, would sign
/// tokens the same process could not validate.
/// </summary>
public sealed record JwtSigningKey(byte[] Value);
