using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Events.Queries.GetOrganizerReport;

public sealed class GetOrganizerReportQueryValidator : AbstractValidator<GetOrganizerReportQuery>
{
    public GetOrganizerReportQueryValidator()
    {
        RuleFor(query => query.Search)
            .MaximumLength(EventRules.MaxTitleLength);

        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
