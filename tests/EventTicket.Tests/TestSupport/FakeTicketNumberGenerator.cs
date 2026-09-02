using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// With no arguments, hands out a fresh number on every call - safe as a default for tests
/// that register more than one ticket and don't care what the numbers are. Given a fixed
/// sequence, hands those out instead (repeating the last one once exhausted), so a test can
/// force a specific draw - typically one that collides with a ticket already in the database -
/// and prove the handler retries rather than trusting it.
/// </summary>
public sealed class FakeTicketNumberGenerator(params string[] sequence) : ITicketNumberGenerator
{
    private int _next;

    public string Generate(DateTimeOffset issuedAt)
    {
        if (sequence.Length == 0)
        {
            return $"EVT-{issuedAt.Year}-{_next++:D6}";
        }

        var value = sequence[Math.Min(_next, sequence.Length - 1)];
        _next++;
        return value;
    }
}
