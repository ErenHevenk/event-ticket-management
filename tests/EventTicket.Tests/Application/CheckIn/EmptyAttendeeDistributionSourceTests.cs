using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Enums;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.CheckIn;

public class EmptyAttendeeDistributionSourceTests
{
    [Fact]
    public async Task Names_alone_are_not_charted()
    {
        await using var context = EventWorld.Create();
        var eventId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(id: eventId, organizerId: EventWorld.OrganizerId));
        var source = new EmptyAttendeeDistributionSource(context);

        var input = await source.GetAsync(eventId, CancellationToken.None);

        Assert.Empty(input.CollectedMetrics);
        Assert.Empty(input.Attendees);
    }

    [Fact]
    public async Task An_identity_number_is_never_a_chart()
    {
        await using var context = EventWorld.Create();
        var eventId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(
            id: eventId,
            organizerId: EventWorld.OrganizerId,
            requiredFields: [AttendeeField.IdNumber]));
        var source = new EmptyAttendeeDistributionSource(context);

        var input = await source.GetAsync(eventId, CancellationToken.None);

        Assert.Empty(input.CollectedMetrics);
        Assert.Empty(input.Attendees);
    }

    [Fact]
    public async Task Gender_DateOfBirth_and_Nationality_become_the_three_charts_in_contract_order()
    {
        await using var context = EventWorld.Create();
        var eventId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(
            id: eventId,
            organizerId: EventWorld.OrganizerId,
            requiredFields:
            [
                AttendeeField.Nationality,
                AttendeeField.IdNumber,
                AttendeeField.DateOfBirth,
                AttendeeField.Gender
            ]));
        var source = new EmptyAttendeeDistributionSource(context);

        var input = await source.GetAsync(eventId, CancellationToken.None);

        Assert.Equal(
            [
                CollectedAttendeeMetric.Gender,
                CollectedAttendeeMetric.Age,
                CollectedAttendeeMetric.Nationality
            ],
            input.CollectedMetrics);
        Assert.Empty(input.Attendees);
    }

    [Fact]
    public async Task DateOfBirth_gates_the_age_chart()
    {
        await using var context = EventWorld.Create();
        var eventId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(
            id: eventId,
            organizerId: EventWorld.OrganizerId,
            requiredFields: [AttendeeField.DateOfBirth]));
        var source = new EmptyAttendeeDistributionSource(context);

        var input = await source.GetAsync(eventId, CancellationToken.None);

        Assert.Equal([CollectedAttendeeMetric.Age], input.CollectedMetrics);
    }
}
