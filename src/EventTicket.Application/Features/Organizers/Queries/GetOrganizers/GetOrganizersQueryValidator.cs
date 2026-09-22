using FluentValidation;

namespace EventTicket.Application.Features.Organizers.Queries.GetOrganizers;

public sealed class GetOrganizersQueryValidator : AbstractValidator<GetOrganizersQuery>
{
    public GetOrganizersQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
