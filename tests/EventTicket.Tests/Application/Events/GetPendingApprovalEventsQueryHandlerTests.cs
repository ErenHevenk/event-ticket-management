using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Events.Queries.GetPendingApprovalEvents;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// The Admin queue. Only pending events, only an Admin, and the detail shape so they can
/// decide without a second fetch.
/// </summary>
public class GetPendingApprovalEventsQueryHandlerTests
{
    private static readonly Guid PendingId = Guid.CreateVersion7();
    private static readonly Guid OtherPendingId = Guid.CreateVersion7();
    private static readonly Guid DraftId = Guid.CreateVersion7();
    private static readonly Guid PublishedId = Guid.CreateVersion7();

    [Fact]
    public async Task An_admin_sees_every_pending_event_and_nothing_else()
    {
        await using var context = Arrange();

        var result = await Queue(context).Handle(
            new GetPendingApprovalEventsQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.All(result.Items, item => Assert.Equal(EventStatus.PendingApproval, item.Status));
        Assert.Contains(result.Items, item => item.Id == PendingId);
        Assert.Contains(result.Items, item => item.Id == OtherPendingId);
        Assert.DoesNotContain(result.Items, item => item.Id == DraftId);
        Assert.DoesNotContain(result.Items, item => item.Id == PublishedId);
    }

    [Fact]
    public async Task The_queue_carries_who_submitted_and_what_they_wrote()
    {
        await using var context = Arrange();

        var result = await Queue(context).Handle(
            new GetPendingApprovalEventsQuery(), CancellationToken.None);

        var row = Assert.Single(result.Items, item => item.Id == PendingId);

        Assert.Equal("Olivia Organizer", row.OrganizerName);
        Assert.Equal("Hands-on sessions, bring a laptop.", row.Description);
    }

    [Fact]
    public async Task An_organizer_cannot_read_the_queue()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Queue(context, EventWorld.OrganizerId, UserRole.Organizer).Handle(
                new GetPendingApprovalEventsQuery(), CancellationToken.None));
    }

    [Fact]
    public async Task The_total_count_describes_the_whole_queue_not_the_page()
    {
        await using var context = Arrange();

        var result = await Queue(context).Handle(
            new GetPendingApprovalEventsQuery(Page: 1, PageSize: 1), CancellationToken.None);

        Assert.Single(result.Items);
        Assert.Equal(2, result.TotalCount);
        Assert.True(result.HasNext);
    }

    [Fact]
    public async Task Soonest_first()
    {
        await using var context = Arrange();

        var result = await Queue(context).Handle(
            new GetPendingApprovalEventsQuery(), CancellationToken.None);

        Assert.Equal(PendingId, result.Items.First().Id);
        Assert.Equal(OtherPendingId, result.Items.Last().Id);
    }

    private static GetPendingApprovalEventsQueryHandler Queue(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Admin) =>
        new(context, new FakeCurrentUser(userId ?? EventWorld.AdminId, role));

    private static ApplicationDbContext Arrange()
    {
        var context = EventWorld.Create();

        var pending = EventWorld.NewEvent(
            id: PendingId,
            title: "Waiting",
            status: EventStatus.PendingApproval,
            startHour: 10,
            endHour: 14);
        pending.Description = "Hands-on sessions, bring a laptop.";

        context.Seed(
            pending,
            EventWorld.NewEvent(
                id: OtherPendingId,
                organizerId: EventWorld.OtherOrganizerId,
                title: "Also waiting",
                status: EventStatus.PendingApproval,
                startHour: 16,
                endHour: 18),
            EventWorld.NewEvent(id: DraftId, title: "Still a draft", startHour: 8, endHour: 9),
            EventWorld.NewEvent(
                id: PublishedId,
                title: "Already public",
                status: EventStatus.Published,
                venueId: EventWorld.SmallRoomId,
                startHour: 10,
                endHour: 12));

        return context;
    }
}
