using FluentValidation;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardDistributions;

public sealed class GetEventDashboardDistributionsQueryValidator
    : AbstractValidator<GetEventDashboardDistributionsQuery>
{
    public GetEventDashboardDistributionsQueryValidator()
    {
        RuleFor(query => query.EventId).NotEmpty();
    }
}
