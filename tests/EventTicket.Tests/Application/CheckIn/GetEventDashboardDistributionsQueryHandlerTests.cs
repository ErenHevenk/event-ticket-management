using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardDistributions;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.CheckIn;

public class GetEventDashboardDistributionsQueryHandlerTests
{
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid OtherOrganizerId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task An_event_that_asked_for_nothing_returns_no_charts()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new EmptyAttendeeDistributionSource(context));

        var result = await handler.Handle(
            new GetEventDashboardDistributionsQuery(EventId), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
        Assert.Empty(result.Charts);
    }

    [Fact]
    public async Task An_event_that_asked_for_gender_returns_that_chart_with_no_slices_until_snapshots_exist()
    {
        await using var context = Arrange();
        context.EventRequiredFields.Add(new EventRequiredField
        {
            EventId = EventId,
            Field = AttendeeField.Gender
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(
            context,
            OrganizerId,
            UserRole.Organizer,
            new EmptyAttendeeDistributionSource(context));

        var result = await handler.Handle(
            new GetEventDashboardDistributionsQuery(EventId), CancellationToken.None);

        var chart = Assert.Single(result.Charts);
        Assert.Equal(CollectedAttendeeMetric.Gender, chart.Metric);
        Assert.Empty(chart.Slices);
    }

    [Fact]
    public async Task Charts_the_metrics_the_source_says_were_collected()
    {
        await using var context = Arrange();
        var source = new StubSource(new AttendeeDistributionInput(
            [CollectedAttendeeMetric.Gender, CollectedAttendeeMetric.Nationality],
            [
                new AttendeeSnapshot("Female", null, "Turkiye"),
                new AttendeeSnapshot("PreferNotToSay", null, "UnitedKingdom")
            ]));
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, source);

        var result = await handler.Handle(
            new GetEventDashboardDistributionsQuery(EventId), CancellationToken.None);

        Assert.Equal(2, result.Charts.Count);
        Assert.Equal(CollectedAttendeeMetric.Gender, result.Charts[0].Metric);
        Assert.Equal(CollectedAttendeeMetric.Nationality, result.Charts[1].Metric);
        Assert.DoesNotContain(result.Charts, chart => chart.Metric == CollectedAttendeeMetric.Age);
    }

    [Fact]
    public async Task Refuses_another_organizer()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context, OtherOrganizerId, UserRole.Organizer, new EmptyAttendeeDistributionSource(context));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new GetEventDashboardDistributionsQuery(EventId), CancellationToken.None));
    }

    [Fact]
    public async Task An_admin_may_read_any_event()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context, Guid.CreateVersion7(), UserRole.Admin, new EmptyAttendeeDistributionSource(context));

        var result = await handler.Handle(
            new GetEventDashboardDistributionsQuery(EventId), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new EmptyAttendeeDistributionSource(context));

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetEventDashboardDistributionsQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task A_cancelled_event_is_not_found()
    {
        await using var context = Arrange();
        var calledOff = context.Events.Single(e => e.Id == EventId);
        calledOff.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new EmptyAttendeeDistributionSource(context));

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetEventDashboardDistributionsQuery(EventId), CancellationToken.None));
    }

    private static GetEventDashboardDistributionsQueryHandler HandlerFor(
        ApplicationDbContext context,
        Guid userId,
        UserRole role,
        IAttendeeDistributionSource source) =>
        new(context, new FakeCurrentUser(userId, role), source, new FakeClock());

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = OrganizerId,
            Name = "Olivia Organizer",
            Email = "organizer@eventticket.local",
            PasswordHash = "hash",
            Role = UserRole.Organizer,
            CreatedDate = now
        });
        context.Users.Add(new User
        {
            Id = OtherOrganizerId,
            Name = "Other Organizer",
            Email = "other@eventticket.local",
            PasswordHash = "hash",
            Role = UserRole.Organizer,
            CreatedDate = now
        });
        context.Venues.Add(new Venue
        {
            Id = venueId,
            Name = "Main Auditorium",
            Address = "Somewhere",
            City = "İstanbul",
            Capacity = 250
        });
        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });
        context.Events.Add(new Event
        {
            Id = EventId,
            OrganizerId = OrganizerId,
            VenueId = venueId,
            CategoryId = categoryId,
            Title = "Angular and .NET Meetup",
            CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
            PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
            Capacity = 100,
            Status = EventStatus.Published,
            StartDate = now.AddHours(1),
            EndDate = now.AddHours(5),
            RegistrationStartDate = now.AddDays(-30),
            RegistrationEndDate = now.AddDays(-1),
            CreatedDate = now.AddDays(-40)
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return context;
    }

    private sealed class StubSource(AttendeeDistributionInput input) : IAttendeeDistributionSource
    {
        public Task<AttendeeDistributionInput> GetAsync(
            Guid eventId,
            CancellationToken cancellationToken) =>
            Task.FromResult(input);
    }
}
