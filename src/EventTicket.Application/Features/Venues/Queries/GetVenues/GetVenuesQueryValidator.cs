using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Venues.Queries.GetVenues;

public sealed class GetVenuesQueryValidator : AbstractValidator<GetVenuesQuery>
{
    public GetVenuesQueryValidator()
    {
        RuleFor(query => query.Search)
            .MaximumLength(VenueRules.MaxAddressLength);

        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
