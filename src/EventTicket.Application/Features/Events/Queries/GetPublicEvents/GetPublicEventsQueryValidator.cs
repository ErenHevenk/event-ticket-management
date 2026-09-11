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

        // A city that names no province is refused rather than answered with an empty page,
        // the same as an inverted date or price range and for the same reason: no event can
        // ever be in Atlantis, so an empty list would look like an answer instead of a typo.
        //
        // Any spelling is accepted - the handler resolves it to the canonical name - so the
        // links written against #97's documented  keep working.
        RuleFor(query => query.City)
            .Must(city => TurkiyeProvinces.IsProvince(city))
            .When(query => !string.IsNullOrWhiteSpace(query.City))
            .WithMessage("'{PropertyValue}' is not one of the 81 provinces.");

        // Asking this endpoint for drafts, submissions or cancelled events is refused rather
        // than quietly answered with an empty page, so a caller is told the filter means
        // nothing here.
        RuleFor(query => query.Status)
            .Must(status => status is null || EventRules.IsVisibleToParticipants(status.Value))
            .WithMessage("Draft, pending and cancelled events are not listed here.");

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

        // Over HTTP this rule never fires, and that was worth measuring rather than assuming:
        // the scalar enum binder does its own IsDefined check, so timeframe=99 and
        // timeframe=Yesterday are both refused with 400 before a query object is ever built
        // (timeframe=1 and timeframe=2 bind, being defined members). The attendee field list
        // behaved differently - there [99] bound cleanly - because that is a collection, and
        // element binding does not check.
        //
        // It stays because the query is the Application layer's own contract and MediatR is
        // not only reachable from that one action: an in-process caller can hand over a cast
        // nobody checked. The same reason the price bounds are validated here rather than
        // trusted to the controller signature.
        RuleFor(query => query.Timeframe)
            .IsInEnum()
            .When(query => query.Timeframe.HasValue)
            .WithMessage("Timeframe must be Upcoming or Past.");

        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
