namespace EventTicket.Domain.Rules;

/// <summary>
/// What makes a venue description valid, and the one thing that makes changing one
/// dangerous: an event was already sized against the number this venue used to carry.
/// </summary>
public static class VenueRules
{
    public const int MaxNameLength = 200;
    public const int MaxAddressLength = 500;
    public const int MaxCityLength = 100;

    /// <summary>A venue is defined by the seats it physically has. Zero of them is not a venue.</summary>
    public static bool IsCapacityValid(int capacity) => capacity > 0;

    /// <summary>
    /// Rule 3 read the other way round. The published rule stops an event from exceeding its
    /// venue; the same pair of numbers can also be broken by shrinking the venue afterwards,
    /// which would strand an event that was legal when it was published.
    /// </summary>
    /// <param name="newCapacity">The capacity the venue is being changed to.</param>
    /// <param name="largestScheduledEventCapacity">
    /// The biggest capacity among the events still standing at this venue, or zero when
    /// there are none.
    /// </param>
    public static bool CanResizeTo(int newCapacity, int largestScheduledEventCapacity) =>
        EventRules.FitsInVenue(largestScheduledEventCapacity, newCapacity);
}
