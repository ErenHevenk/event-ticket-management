using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicket.Infrastructure.Persistence.Seed;

/// <summary>
/// Puts a freshly migrated database into the state the team develops against: the lookup
/// rows every screen needs, and one account per role to sign in with.
///
/// It seeds no events and no tickets. Those are created through the API during a demo, so
/// that what gets shown is the real flow rather than rows somebody inserted.
///
/// Every step is skipped when its table already has rows, so running it twice changes
/// nothing. It is called only outside Production - see the guard at the call site.
/// </summary>
public static class DatabaseSeeder
{
    /// <summary>
    /// The password every seeded account shares. It is a development convenience and is
    /// documented in the README; nothing in this repository is meant to be deployed with
    /// these accounts present.
    /// </summary>
    public const string DevelopmentPassword = "Passw0rd!";

    public static async Task SeedAsync(
        ApplicationDbContext context,
        IPasswordHasher passwordHasher,
        IDateTimeProvider clock,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var seededCities = await SeedCitiesAsync(context, cancellationToken);
        var seededCategories = await SeedCategoriesAsync(context, cancellationToken);
        var seededVenues = await SeedVenuesAsync(context, cancellationToken);
        var seededUsers = await SeedUsersAsync(context, passwordHasher, clock, cancellationToken);

        if (seededCities + seededCategories + seededVenues + seededUsers == 0)
        {
            logger.LogInformation("Seed data is already present; nothing was inserted.");
            return;
        }

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded {Cities} cities, {Categories} categories, {Venues} venues and {Users} users.",
            seededCities,
            seededCategories,
            seededVenues,
            seededUsers);
    }

    private static async Task<int> SeedCitiesAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        if (await context.Cities.AnyAsync(cancellationToken))
        {
            return 0;
        }

        // The whole table, from the one source the validator reads too (ADR-0210). Venues have
        // a foreign key into this, so it is seeded before them.
        var cities = TurkiyeProvinces.All
            .Select(province => new City
            {
                Name = province.Name,
                Ordinal = province.Ordinal,
                Slug = province.Slug
            })
            .ToArray();

        context.Cities.AddRange(cities);

        return cities.Length;
    }

    private static async Task<int> SeedCategoriesAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        if (await context.Categories.AnyAsync(cancellationToken))
        {
            return 0;
        }

        // The shipped vocabulary, slug and all - ADR-0020 section 8 for the list, ADR-0208 for
        // why each carries a key rather than being identified by its name.
        var categories = CategoryVocabulary.All
            .Select(entry => new Category { Name = entry.Name, Slug = entry.Slug })
            .ToArray();
        context.Categories.AddRange(categories);

        return categories.Length;
    }

    private static async Task<int> SeedVenuesAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        if (await context.Venues.AnyAsync(cancellationToken))
        {
            return 0;
        }

        Venue[] venues =
        [
            new()
            {
                Name = "Main Auditorium",
                Address = "Teknopark İstanbul, Pendik, İstanbul",
                City = "İstanbul",
                Capacity = 250
            },
            new()
            {
                Name = "Workshop Room B",
                Address = "Teknopark İstanbul, Pendik, İstanbul",
                City = "İstanbul",
                Capacity = 40
            }
        ];

        context.Venues.AddRange(venues);

        return venues.Length;
    }

    private static async Task<int> SeedUsersAsync(
        ApplicationDbContext context,
        IPasswordHasher passwordHasher,
        IDateTimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (await context.Users.AnyAsync(cancellationToken))
        {
            return 0;
        }

        var hash = passwordHasher.Hash(DevelopmentPassword);
        var now = clock.UtcNow;

        (string Name, string Email, UserRole Role, bool IsApproved)[] people =
        [
            ("System Admin", "admin@eventticket.local", UserRole.Admin, true),
            ("Olivia Organizer", "organizer@eventticket.local", UserRole.Organizer, true),
            // Unapproved on purpose, so the admin organizer-directory screen has something to
            // approve out of the box rather than starting empty.
            ("Noah Pending", "organizer.pending@eventticket.local", UserRole.Organizer, false),
            ("Sam Staff", "staff@eventticket.local", UserRole.Staff, true),
            ("Pat Participant", "participant1@eventticket.local", UserRole.Participant, true),
            ("Robin Participant", "participant2@eventticket.local", UserRole.Participant, true)
        ];

        var users = people
            .Select(person => new User
            {
                Name = person.Name,
                // Lower-cased with the invariant culture on purpose. Under a Turkish locale
                // "I".ToLower() is not "i", which would let two accounts differ by a dotted
                // capital I and both slip past the unique index.
                Email = person.Email.ToLowerInvariant(),
                PasswordHash = hash,
                Role = person.Role,
                IsApproved = person.IsApproved,
                CreatedDate = now
            })
            .ToArray();

        context.Users.AddRange(users);

        return users.Length;
    }
}
