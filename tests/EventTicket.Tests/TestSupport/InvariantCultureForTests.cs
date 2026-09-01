using System.Globalization;
using System.Runtime.CompilerServices;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// Pins the whole test assembly to the invariant culture before the first test runs.
///
/// The handler tests use the EF Core in-memory provider, so a call the real application
/// hands to PostgreSQL - <c>lower()</c>, which has no culture - is executed by .NET
/// instead, on the culture of whoever's machine is running the suite. On a tr-TR machine
/// "ISTANBUL" lowercases to "ıstanbul" with a dotless i and a search test fails for a
/// reason that has nothing to do with the handler.
///
/// Pinning it here makes the in-memory provider behave the way the database does, so a
/// green suite means the same thing on every machine. See ADR-0200.
/// </summary>
internal static class InvariantCultureForTests
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }
}
