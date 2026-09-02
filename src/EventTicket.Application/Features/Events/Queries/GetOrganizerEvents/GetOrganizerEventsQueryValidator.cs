using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Events.Queries.GetOrganizerEvents;

public sealed class GetOrganizerEventsQueryValidator : AbstractValidator<GetOrganizerEventsQuery>
{
    public GetOrganizerEventsQueryValidator()
    {
        RuleFor(query => query.Search)
            .MaximumLength(EventRules.MaxTitleLength);

        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
