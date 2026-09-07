using EventTicket.Application.Features.CheckIn.Common;
using Xunit;

namespace EventTicket.Tests.Application.CheckIn;

public class EmptyTicketRevenueSourceTests
{
    [Fact]
    public async Task An_event_with_no_paid_column_yet_is_zero_not_missing()
    {
        var source = new EmptyTicketRevenueSource();
        var eventId = Guid.CreateVersion7();

        var single = await source.SumPaidForEventAsync(eventId, CancellationToken.None);
        var batch = await source.SumPaidForEventsAsync([eventId], CancellationToken.None);

        Assert.Equal(0.00m, single);
        Assert.Empty(batch);
    }
}
