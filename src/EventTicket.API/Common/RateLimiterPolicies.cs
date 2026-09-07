namespace EventTicket.API.Common;

/// <summary>Names registered against <c>AddRateLimiter</c> in Program.cs.</summary>
public static class RateLimiterPolicies
{
    /// <summary>See ADR-0103 for the window and limit this guards against.</summary>
    public const string ForgotPassword = "ForgotPassword";
}
