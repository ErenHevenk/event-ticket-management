namespace EventTicket.Application.Common.Security;

/// <summary>
/// The claim names in an access token, written down once so the code that issues a token
/// and the code that reads one cannot drift apart. The short JWT names are used directly
/// rather than the long ClaimTypes URIs, and inbound claim mapping is switched off in the
/// API so what is written here is what arrives.
/// </summary>
public static class JwtClaimNames
{
    /// <summary>The user's id.</summary>
    public const string Subject = "sub";

    /// <summary>The user's email address.</summary>
    public const string Email = "email";

    /// <summary>The user's display name.</summary>
    public const string Name = "name";

    /// <summary>The single <see cref="Domain.Enums.UserRole"/> the account holds.</summary>
    public const string Role = "role";

    /// <summary>
    /// "true" or "false", mirroring <see cref="Domain.Entities.User.IsApproved"/>. Absent on a
    /// token issued before this claim existed - readers treat that the same as "true".
    /// </summary>
    public const string IsApproved = "isApproved";
}
