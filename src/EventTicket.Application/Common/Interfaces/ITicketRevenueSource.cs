namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// What was actually paid for tickets that still occupy a seat. Intern 4 totals from this;
/// Intern 3 fills it once <c>Ticket.PricePaid</c> exists (#108). Until then the registered
/// implementation returns zero, so a free event and an unpaid column look the same on
/// screen: <c>0.00</c>, not a missing card (ADR-0020 §3).
///
/// <b>Cancelled tickets are not revenue.</b> This feature has no refunds. A cancelled paid
/// ticket has given the seat back and must not keep inflating the total. Sum
/// <c>PricePaid</c> only where <c>TicketRules.OccupiesSeat</c> is true — never
/// <c>Event.Price × count</c> (ADR-0020 §1).
/// </summary>
public interface ITicketRevenueSource
{
    Task<decimal> SumPaidForEventAsync(Guid eventId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, decimal>> SumPaidForEventsAsync(
        IReadOnlyList<Guid> eventIds,
        CancellationToken cancellationToken);
}
