namespace EventTicket.Application.Features.Events.Dtos;

/// <summary>
/// One page of report rows, and the totals for the whole filtered set standing behind them.
///
/// It carries its own paging fields rather than being a <c>PagedResult&lt;T&gt;</c> because of
/// that second half: a total that summed only the visible page would be wrong in the way a
/// report can least afford, and right often enough - on a single-page set - to go unnoticed.
/// See ADR-0205.
/// </summary>
public sealed record OrganizerReportDto(
    IReadOnlyCollection<EventReportRowDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    OrganizerReportTotalsDto Totals)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPrevious => Page > 1;

    public bool HasNext => Page < TotalPages;
}

/// <summary>
/// The whole filtered set added up.
///
/// The rates here are computed from the summed counts, never averaged from the rows'
/// percentages: a mean of percentages would weigh a ten-seat workshop the same as a
/// five-hundred-seat conference. The same reasoning makes the average rating weighted by how
/// many people answered.
/// </summary>
public sealed record OrganizerReportTotalsDto(
    int EventCount,
    int Capacity,
    int SeatsTaken,
    int CheckedIn,
    int CancelledTickets,
    double FillRate,
    double TurnoutRate,
    int FeedbackCount,
    double AverageRating);
