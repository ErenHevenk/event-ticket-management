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

        // Zero is a legal bound - "free only" is maxPrice=0 - so this is >= where a capacity
        // rule would be >. A negative bound is a caller mistake rather than an empty page.
        RuleFor(query => query.MinPrice)
            .GreaterThanOrEqualTo(0)
            .When(query => query.MinPrice.HasValue);

        RuleFor(query => query.MaxPrice)
            .GreaterThanOrEqualTo(0)
            .When(query => query.MaxPrice.HasValue);

        // The same shape as the date range above, and refused for the same reason: an
        // inverted range can only ever be empty, so answering it with an empty page would
        // hide the mistake rather than report it.
        RuleFor(query => query.MaxPrice)
            .GreaterThanOrEqualTo(query => query.MinPrice!.Value)
            .When(query => query.MinPrice.HasValue && query.MaxPrice.HasValue)
            .WithMessage("The top of the price range cannot be below its bottom.");

        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
