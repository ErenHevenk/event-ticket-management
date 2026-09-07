using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// The stand-in until Intern 3's ticket snapshots and Intern 2's field set exist. Every
/// event looks like it asked for nothing, so the dashboard draws no chart area at all —
/// Situation 101, not a fake pie. Intern 3 replaces this registration; last <c>AddScoped</c>
/// in Infrastructure wins.
/// </summary>
public sealed class EmptyAttendeeDistributionSource : IAttendeeDistributionSource
{
    public Task<AttendeeDistributionInput> GetAsync(
        Guid eventId,
        CancellationToken cancellationToken) =>
        Task.FromResult(new AttendeeDistributionInput([], []));
}
