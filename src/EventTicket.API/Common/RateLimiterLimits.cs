namespace EventTicket.API.Common;

/// <summary>
/// The window and permit count behind each of <see cref="RateLimiterPolicies"/>'s six new
/// policies (ADR-0312), read from configuration rather than fixed in <c>Program.cs</c> - the
/// same reason <c>AiOptions</c> is a bound class and not a set of literals. <c>ForgotPassword</c>
/// (ADR-0103) predates this and is left as it was; only the policies this ADR added are here.
///
/// <para>
/// <b>Why this exists at all.</b> <c>AuthLogin</c>'s default (10 per 5 minutes, per IP) means
/// every account signed in from the same machine shares one bucket - a real cost on a
/// development box, where several seeded accounts are commonly signed into in quick succession
/// from <c>localhost</c>. Fixing that in code would mean detecting "is this a development
/// machine" from inside the limiter; reading the numbers from configuration instead lets
/// <c>appsettings.Development.json</c> simply say so, the same way a developer would turn any
/// other setting up or down for their own machine.
/// </para>
/// </summary>
public sealed class RateLimiterLimits
{
    public const string SectionName = "RateLimiting";

    public PolicyLimits AuthLogin { get; set; } = new() { PermitLimit = 10, WindowMinutes = 5 };
    public PolicyLimits AuthRegister { get; set; } = new() { PermitLimit = 5, WindowMinutes = 15 };
    public PolicyLimits Cart { get; set; } = new() { PermitLimit = 30, WindowMinutes = 1 };
    public PolicyLimits Checkout { get; set; } = new() { PermitLimit = 10, WindowMinutes = 1 };
    public PolicyLimits EventRegistration { get; set; } = new() { PermitLimit = 10, WindowMinutes = 1 };
    public PolicyLimits Waitlist { get; set; } = new() { PermitLimit = 20, WindowMinutes = 1 };

    public sealed class PolicyLimits
    {
        public int PermitLimit { get; set; }
        public int WindowMinutes { get; set; }
    }
}
