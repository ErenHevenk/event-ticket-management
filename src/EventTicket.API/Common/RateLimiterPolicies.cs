namespace EventTicket.API.Common;

/// <summary>Names registered against <c>AddRateLimiter</c> in Program.cs.</summary>
public static class RateLimiterPolicies
{
    /// <summary>See ADR-0103 for the window and limit this guards against.</summary>
    public const string ForgotPassword = "ForgotPassword";

    /// <summary>See ADR-0312. Unauthenticated, partitioned per client IP.</summary>
    public const string AuthLogin = "AuthLogin";

    /// <summary>See ADR-0312. Unauthenticated, partitioned per client IP.</summary>
    public const string AuthRegister = "AuthRegister";

    /// <summary>See ADR-0312. Authenticated, partitioned per caller.</summary>
    public const string Cart = "Cart";

    /// <summary>See ADR-0312. Authenticated, partitioned per caller.</summary>
    public const string Checkout = "Checkout";

    /// <summary>
    /// See ADR-0312. Authenticated, partitioned per caller. Named for the action rather than
    /// reusing "Register" - <see cref="EventTicket.API.Controllers.TicketsController"/>'s
    /// free-registration action and <see cref="EventTicket.API.Controllers.AuthController"/>'s
    /// signup action share that method name, and two policies both called "Register" would be
    /// a standing invitation to wire the wrong one to the wrong endpoint.
    /// </summary>
    public const string EventRegistration = "EventRegistration";

    /// <summary>See ADR-0312. Authenticated, partitioned per caller.</summary>
    public const string Waitlist = "Waitlist";
}
