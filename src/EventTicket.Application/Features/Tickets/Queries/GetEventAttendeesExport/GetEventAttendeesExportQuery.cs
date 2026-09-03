using EventTicket.Application.Features.Tickets.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Tickets.Queries.GetEventAttendeesExport;

/// <summary>Every ticket for one event, as a CSV file the organizer can download.</summary>
public sealed record GetEventAttendeesExportQuery(Guid EventId) : IRequest<AttendeeExportDto>;
