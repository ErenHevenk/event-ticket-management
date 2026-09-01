using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using IdentityHasher = Microsoft.AspNetCore.Identity.PasswordHasher<EventTicket.Domain.Entities.User>;

namespace EventTicket.Infrastructure.Services;

/// <summary>
/// Wraps the PBKDF2 hasher that ships with ASP.NET Core Identity rather than hand-rolling
/// one: it already salts per password, iterates properly and encodes its own parameters,
/// so an older hash keeps verifying after the defaults move on.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private static readonly IdentityHasher Hasher = new();

    private static readonly User Placeholder = new()
    {
        Name = string.Empty,
        Email = string.Empty,
        PasswordHash = string.Empty
    };

    public string Hash(string password) => Hasher.HashPassword(Placeholder, password);

    public bool Verify(string password, string hash) =>
        Hasher.VerifyHashedPassword(Placeholder, hash, password)
            is PasswordVerificationResult.Success
            or PasswordVerificationResult.SuccessRehashNeeded;
}
