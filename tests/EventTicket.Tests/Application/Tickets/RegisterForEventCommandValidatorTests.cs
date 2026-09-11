using EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// The one bound this validator did not have: an upper limit on how many attendees a single
/// registration can claim. `CheckoutCommandValidator` bounds a checkout line the same way;
/// this endpoint had nothing, so an arbitrarily large `Attendees` array reached the handler
/// before anything refused it. An empty list stays legal throughout - it means one
/// unattributed ticket, per the command's own doc comment, and that is not what this bound is
/// about.
/// </summary>
public class RegisterForEventCommandValidatorTests
{
    private static AttendeeDetails Blank() => new(null, null, null, null, null, null);

    private static RegisterForEventCommand CommandWith(int attendeeCount) =>
        new(Guid.CreateVersion7(), [.. Enumerable.Repeat(Blank(), attendeeCount)]);

    [Fact]
    public void An_empty_attendee_list_is_still_accepted()
    {
        var result = new RegisterForEventCommandValidator().Validate(CommandWith(0));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Exactly_the_maximum_is_accepted()
    {
        var result = new RegisterForEventCommandValidator()
            .Validate(CommandWith(TicketRules.MaxTicketsPerPersonPerEvent));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void One_past_the_maximum_is_refused()
    {
        var result = new RegisterForEventCommandValidator()
            .Validate(CommandWith(TicketRules.MaxTicketsPerPersonPerEvent + 1));

        Assert.False(result.IsValid);
        Assert.Equal(
            $"{nameof(RegisterForEventCommand.Attendees)}.Count",
            Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void An_absurdly_large_party_is_refused_by_the_same_rule()
    {
        // The shape of the gap this closes - nothing stopped a request like this from ever
        // reaching the handler before.
        var result = new RegisterForEventCommandValidator().Validate(CommandWith(100_000));

        Assert.False(result.IsValid);
    }
}
