using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;

namespace EventTicket.Application.Features.Events.Queries.GetOrganizerReport;

/// <summary>
/// The organizer's events side by side, with what each one filled, admitted and scored.
///
/// The filters are deliberately the same three the "my events" grid takes, so a report and
/// the grid it was opened from describe the same set of events rather than two different
/// ones. The organizer comes from the token for the same reason it does there: there is no id
/// to tamper with, and an admin sees everything, which is what rule 11 says about admins.
/// </summary>
public sealed record GetOrganizerReportQuery(
    string? Search = null,
    EventStatus? Status = null,
    int Page = 1,
    int PageSize = 20) : IRequest<OrganizerReportDto>;
