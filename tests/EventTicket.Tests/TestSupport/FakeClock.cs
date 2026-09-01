using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Tests.TestSupport;

/// <summary>A clock the test decides, so time-dependent rules can be checked in a second.</summary>
public sealed class FakeClock(DateTimeOffset now) : IDateTimeProvider
{
    public static readonly DateTimeOffset DefaultNow =
        new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    public FakeClock() : this(DefaultNow) { }

    public DateTimeOffset UtcNow { get; set; } = now;
}
