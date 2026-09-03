using EventTicket.Application.Features.Reports.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Reports.Queries.GetOrganizerReport;

/// <summary>Totals across every event the caller runs. No parameters - the organizer is the caller.</summary>
public sealed record GetOrganizerReportQuery : IRequest<OrganizerReportDto>;
