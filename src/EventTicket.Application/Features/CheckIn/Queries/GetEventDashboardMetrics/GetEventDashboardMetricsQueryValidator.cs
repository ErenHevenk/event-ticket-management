using FluentValidation;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardMetrics;

public sealed class GetEventDashboardMetricsQueryValidator
    : AbstractValidator<GetEventDashboardMetricsQuery>
{
    public GetEventDashboardMetricsQueryValidator()
    {
        RuleFor(query => query.EventId).NotEmpty();
    }
}
