namespace EventTicket.Application.Features.CheckIn.Dtos;

/// <summary>
/// Tickets still holding a seat, and what they paid, for the live dashboard. Accurate as
/// of this request: registration does not broadcast, so these numbers do not move with
/// <c>DashboardUpdated</c> — the same answer the pies already give.
/// </summary>
public sealed record EventDashboardRevenueDto(
    Guid EventId,
    int TicketsSold,
    decimal GrossRevenue);
