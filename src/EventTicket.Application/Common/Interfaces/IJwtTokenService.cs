using EventTicket.Application.Common.Models;
using EventTicket.Domain.Entities;

namespace EventTicket.Application.Common.Interfaces;

/// <summary>Issues the two tokens the authentication feature hands back to the client.</summary>
public interface IJwtTokenService
{
    /// <summary>
    /// A short-lived signed JWT carrying the claim names in
    /// <see cref="Security.JwtClaimNames"/>, the same ones the API validates against.
    /// </summary>
    IssuedToken CreateAccessToken(User user);

    /// <summary>
    /// A long-lived opaque random value. Not a JWT: it carries no claims and is meaningless
    /// outside a lookup against <see cref="IApplicationDbContext.RefreshTokens"/>, which is
    /// what lets it be revoked.
    /// </summary>
    IssuedToken CreateRefreshTokenValue();
}
