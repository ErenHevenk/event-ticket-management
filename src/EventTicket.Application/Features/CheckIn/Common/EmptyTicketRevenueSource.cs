using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// Stub until Intern 3's <c>Ticket.PricePaid</c> column exists. Always <c>0.00</c>, which
/// is also the honest answer for every event today (ADR-0020 §3: free is a price of zero).
/// Last <c>AddScoped</c> in Infrastructure wins when the real reader lands.
/// </summary>
public sealed class EmptyTicketRevenueSource : ITicketRevenueSource
{
    public Task<decimal> SumPaidForEventAsync(Guid eventId, CancellationToken cancellationToken) =>
        Task.FromResult(0.00m);

    public Task<IReadOnlyDictionary<Guid, decimal>> SumPaidForEventsAsync(
        IReadOnlyList<Guid> eventIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, decimal>>(new Dictionary<Guid, decimal>());
}
