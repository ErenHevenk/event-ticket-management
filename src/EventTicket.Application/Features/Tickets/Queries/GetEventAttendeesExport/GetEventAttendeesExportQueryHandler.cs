using System.Text;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Queries.GetEventAttendeesExport;

public sealed class GetEventAttendeesExportQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetEventAttendeesExportQuery, AttendeeExportDto>
{
    public async Task<AttendeeExportDto> Handle(
        GetEventAttendeesExportQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);

        // Rule 11 - an organizer's attendee list belongs to the organizer who ran the event.
        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only export attendees for your own events.");
        }

        // Cancelled tickets stay in - the Status column is what tells them apart, not a filter.
        // An organizer asking "who was on my list" wants the full record, churn included.
        //
        // Name comes from the ticket's own attendee snapshot when there is one, falling back
        // to the account holder's name otherwise (AttendeeNaming.Resolve, applied after this
        // query materialises) - the same fix as the my-tickets and ticket-detail reads,
        // corrected here in the same commit since this file is also mine. A friend's ticket
        // must not export under the registering account's own name.
        //
        // Never AttendeeIdNumber, masked or otherwise (ADR-0019 decision 5) - not added here,
        // and not to be added later no matter how convenient a fourth consumer makes it look.
        var rows = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == request.EventId)
            .OrderBy(ticket => ticket.CreatedDate)
            .ThenBy(ticket => ticket.TicketNumber)
            .Select(ticket => new
            {
                ticket.TicketNumber,
                AccountName = ticket.User!.Name,
                ticket.AttendeeFirstName,
                ticket.AttendeeSurname,
                ticket.User!.Email,
                ticket.Status,
                ticket.CreatedDate,
                CheckedInDate = ticket.CheckIn != null ? ticket.CheckIn.CheckedInDate : (DateTimeOffset?)null
            })
            .ToListAsync(cancellationToken);

        var csvText = AttendeeCsvFormatter.Write(rows.Select(row => new AttendeeRow(
            row.TicketNumber,
            AttendeeNaming.Resolve(row.AttendeeFirstName, row.AttendeeSurname, row.AccountName),
            row.Email,
            row.Status,
            row.CreatedDate,
            row.CheckedInDate)));

        // A BOM up front is what makes Excel read this as UTF-8 instead of guessing the
        // system codepage and mangling every non-ASCII name - the exact locale-correctness
        // instinct ADR-0012 already applies to validation messages.
        var content = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csvText))
            .ToArray();

        return new AttendeeExportDto(BuildFileName(@event.Title), content);
    }

    private static string BuildFileName(string eventTitle)
    {
        var slug = new string(eventTitle
            .Select(character => char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : '-')
            .ToArray());

        while (slug.Contains("--"))
        {
            slug = slug.Replace("--", "-");
        }

        slug = slug.Trim('-');

        return $"attendees-{(string.IsNullOrEmpty(slug) ? "event" : slug)}.csv";
    }
}
