using FluentValidation;

namespace EventTicket.Application.Features.Events.Queries.GetPendingApprovalEvents;

public sealed class GetPendingApprovalEventsQueryValidator
    : AbstractValidator<GetPendingApprovalEventsQuery>
{
    public GetPendingApprovalEventsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
