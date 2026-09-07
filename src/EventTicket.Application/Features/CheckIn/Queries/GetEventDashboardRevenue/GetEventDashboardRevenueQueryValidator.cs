using FluentValidation;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardRevenue;

public sealed class GetEventDashboardRevenueQueryValidator
    : AbstractValidator<GetEventDashboardRevenueQuery>
{
    public GetEventDashboardRevenueQueryValidator()
    {
        RuleFor(query => query.EventId).NotEmpty();
    }
}
