namespace EventTicket.Application.Features.Auth.Dtos;

/// <summary>Returned by register, login and refresh - always a fresh token pair.</summary>
public sealed record AuthResultDto(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);
