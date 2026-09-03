using FluentValidation;

namespace EventTicket.Application.Features.Tickets.Queries.GetEventAttendeesExport;

public sealed class GetEventAttendeesExportQueryValidator
    : AbstractValidator<GetEventAttendeesExportQuery>
{
    public GetEventAttendeesExportQueryValidator()
    {
        RuleFor(query => query.EventId).NotEmpty();
    }
}
