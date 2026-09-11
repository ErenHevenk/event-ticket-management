using EventTicket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// A private database per test, so tests never see each other.
///
/// The in-memory provider is used deliberately: these tests are about what the handlers
/// decide, and the unique indexes and check constraints that back those decisions are
/// verified against real PostgreSQL instead - see docs/TESTING.md.
/// </summary>
public static class TestDatabase
{
    public static ApplicationDbContext Create()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"eventticket-tests-{Guid.NewGuid()}")
            .Options;

        return new TestApplicationDbContext(options);
    }
}
