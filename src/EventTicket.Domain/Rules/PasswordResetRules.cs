namespace EventTicket.Domain.Rules;

/// <summary>See ADR-0103 for why these particular numbers.</summary>
public static class PasswordResetRules
{
    /// <summary>
    /// How long a reset link stays valid. Short enough that a link sitting in an inbox is a
    /// small window, long enough that finding and opening the email is not a race.
    /// </summary>
    public const int TokenLifetimeMinutes = 30;
}
