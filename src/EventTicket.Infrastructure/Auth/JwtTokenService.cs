using System.Security.Cryptography;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Common.Security;
using EventTicket.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EventTicket.Infrastructure.Auth;

public sealed class JwtTokenService(
    JwtSigningKey signingKey,
    IConfiguration configuration,
    IDateTimeProvider clock) : IJwtTokenService
{
    public IssuedToken CreateAccessToken(User user)
    {
        var jwt = configuration.GetSection("Jwt");
        var expiresAt = clock.UtcNow.AddMinutes(jwt.GetValue("AccessTokenMinutes", 15));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(signingKey.Value), SecurityAlgorithms.HmacSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt["Issuer"] ?? "EventTicket",
            Audience = jwt["Audience"] ?? "EventTicket.Client",
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = credentials,
            // The same short claim names JwtClaimNames documents and CurrentUser reads -
            // MapInboundClaims is off in the API precisely so these arrive unchanged.
            Claims = new Dictionary<string, object>
            {
                [JwtClaimNames.Subject] = user.Id.ToString(),
                [JwtClaimNames.Email] = user.Email,
                [JwtClaimNames.Name] = user.Name,
                [JwtClaimNames.Role] = user.Role.ToString(),
                [JwtClaimNames.IsApproved] = user.IsApproved ? "true" : "false",
            },
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);

        return new IssuedToken(token, expiresAt);
    }

    public IssuedToken CreateRefreshTokenValue()
    {
        var jwt = configuration.GetSection("Jwt");
        var expiresAt = clock.UtcNow.AddDays(jwt.GetValue("RefreshTokenDays", 7));

        // 64 random bytes, base64url so the value is transport-safe. Nothing to decode:
        // its only job is to be looked up in refresh_tokens.
        var value = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));

        return new IssuedToken(value, expiresAt);
    }
}
