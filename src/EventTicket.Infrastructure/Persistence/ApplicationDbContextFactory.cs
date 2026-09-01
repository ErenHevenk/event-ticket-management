using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EventTicket.Infrastructure.Persistence;

/// <summary>
/// Used by the dotnet-ef tooling, and by nothing else at runtime.
///
/// Its point is that adding a migration does not need a running database, a configured
/// connection string or a bootable API: EF only needs a provider to know what SQL to write.
/// A real connection string is picked up from the environment when one is there, which is
/// what makes commands that do touch the database work from the same place.
/// </summary>
public sealed class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    private const string ConnectionStringVariable = "ConnectionStrings__Default";

    /// <summary>
    /// Enough for the provider to build a model. Nothing connects to it while a migration
    /// is being scaffolded.
    /// </summary>
    private const string DesignTimeFallback =
        "Host=localhost;Port=5433;Database=eventticket;Username=eventticket;Password=design-time";

    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable(ConnectionStringVariable) ?? DesignTimeFallback;

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new ApplicationDbContext(options);
    }
}
