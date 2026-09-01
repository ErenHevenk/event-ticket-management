namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// The single source of "now". Injecting it is what makes registration windows and
/// "event must be completed" rules testable without waiting for the clock.
/// </summary>
public interface IDateTimeProvider
{
    DateTimeOffset UtcNow { get; }
}
