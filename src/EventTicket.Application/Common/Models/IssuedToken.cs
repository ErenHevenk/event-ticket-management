namespace EventTicket.Application.Common.Models;

/// <summary>A generated token value together with the instant it stops being valid.</summary>
public sealed record IssuedToken(string Value, DateTimeOffset ExpiresAt);
