using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Infrastructure.Services;

/// <summary>
/// The one place the real clock is read. Everything stored is UTC, so a participant in
/// Istanbul and an organizer elsewhere are comparing the same instants.
/// </summary>
public sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
