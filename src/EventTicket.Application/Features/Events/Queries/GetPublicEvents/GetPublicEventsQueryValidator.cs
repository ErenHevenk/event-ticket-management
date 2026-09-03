using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Events.Queries.GetPublicEvents;

public sealed class GetPublicEventsQueryValidator : AbstractValidator<GetPublicEventsQuery>
{
    public GetPublicEventsQueryValidator()
    {
        RuleFor(query => query.Search)
            .MaximumLength(EventRules.MaxTitleLength);

        RuleFor(query => query.City)
            .MaximumLength(VenueRules.MaxCityLength);

        // Asking this endpoint for drafts is refused rather than quietly answered with an
        // empty page, so a caller is told the filter means nothing here.
        RuleFor(query => query.Status)
            .Must(status => status is null || EventRules.IsVisibleToParticipants(status.Value))
            .WithMessage($"{nameof(EventStatus.Draft)} events are not listed here.");

        RuleFor(query => query.StartingBefore)
            .GreaterThan(query => query.StartingFrom!.Value)
            .When(query => query.StartingFrom.HasValue && query.StartingBefore.HasValue)
            .WithMessage("The end of the date range must come after its start.");

        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
