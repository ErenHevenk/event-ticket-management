using EventTicket.Application.Features.Tickets.Commands.Checkout;
using EventTicket.Application.Features.Tickets.Common;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// <c>CheckoutLine.SelfIndex</c> (#155): which attendee on a line is the caller. An index rather
/// than a flag on each attendee, so "at most one" is the request's own shape - what is left to
/// check is only that it points at one of the line's attendees, tested at both ends of the range
/// rather than somewhere in the middle of it.
/// </summary>
public class CheckoutCommandValidatorTests
{
    private static AttendeeDetails Someone() => new("Robin", "Attendee", null, null, null, null);

    private static CheckoutCommand OneLineOfThree(int? selfIndex) =>
        new([new CheckoutLine(Guid.CreateVersion7(), [Someone(), Someone(), Someone()], selfIndex)]);

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(2)]
    public void A_self_index_on_one_of_the_lines_own_attendees_is_accepted(int? selfIndex)
    {
        var result = new CheckoutCommandValidator().Validate(OneLineOfThree(selfIndex));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    public void A_self_index_outside_the_lines_attendees_is_refused(int selfIndex)
    {
        var result = new CheckoutCommandValidator().Validate(OneLineOfThree(selfIndex));

        Assert.False(result.IsValid);
        Assert.Equal("Lines[0].SelfIndex", Assert.Single(result.Errors).PropertyName);
    }
}
