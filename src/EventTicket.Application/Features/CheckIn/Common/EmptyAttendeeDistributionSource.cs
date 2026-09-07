using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// Was the production registration until ticket snapshots and the event's field set both
/// existed - see <c>TicketAttendeeDistributionSource</c>, which replaced it in
/// <c>DependencyInjection.cs</c>. Kept as a fixture: every event still looks like it asked
/// for nothing, which is Situation 101 exactly, and tests that want that state should
/// construct this rather than a mock that has to be told to return it.
/// </summary>
public sealed class EmptyAttendeeDistributionSource : IAttendeeDistributionSource
{
    public Task<AttendeeDistributionInput> GetAsync(
        Guid eventId,
        CancellationToken cancellationToken) =>
        Task.FromResult(new AttendeeDistributionInput([], []));
}
