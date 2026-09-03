using EventTicket.Application.Features.Venues.Queries.GetVenues;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Venues;

public class GetVenuesQueryHandlerTests
{
    [Fact]
    public async Task Lists_every_venue_alphabetically()
    {
        await using var context = Arrange();
        var handler = new GetVenuesQueryHandler(context);

        var result = await handler.Handle(new GetVenuesQuery(), CancellationToken.None);

        Assert.Equal(3, result.TotalCount);
        Assert.Equal(
            ["Main Auditorium", "Rooftop Terrace", "Workshop Room B"],
            result.Items.Select(venue => venue.Name));
    }

    [Fact]
    public async Task Search_matches_the_name()
    {
        await using var context = Arrange();
        var handler = new GetVenuesQueryHandler(context);

        var result = await handler.Handle(new GetVenuesQuery("workshop"), CancellationToken.None);

        Assert.Equal("Workshop Room B", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task Search_matches_the_address_too()
    {
        await using var context = Arrange();
        var handler = new GetVenuesQueryHandler(context);

        var result = await handler.Handle(new GetVenuesQuery("kadikoy"), CancellationToken.None);

        Assert.Equal("Rooftop Terrace", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task Search_ignores_case_and_surrounding_space()
    {
        await using var context = Arrange();
        var handler = new GetVenuesQueryHandler(context);

        var result = await handler.Handle(new GetVenuesQuery("  MAIN  "), CancellationToken.None);

        Assert.Equal("Main Auditorium", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task A_search_that_matches_nothing_is_an_empty_page_not_an_error()
    {
        await using var context = Arrange();
        var handler = new GetVenuesQueryHandler(context);

        var result = await handler.Handle(new GetVenuesQuery("stadium"), CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task The_total_count_describes_the_whole_match_not_the_page()
    {
        await using var context = Arrange();
        var handler = new GetVenuesQueryHandler(context);

        var result = await handler.Handle(
            new GetVenuesQuery(Page: 1, PageSize: 2), CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(3, result.TotalCount);
        Assert.True(result.HasNext);
    }

    [Fact]
    public async Task A_later_page_continues_where_the_previous_one_stopped()
    {
        await using var context = Arrange();
        var handler = new GetVenuesQueryHandler(context);

        var result = await handler.Handle(
            new GetVenuesQuery(Page: 2, PageSize: 2), CancellationToken.None);

        Assert.Equal("Workshop Room B", Assert.Single(result.Items).Name);
        Assert.True(result.HasPrevious);
        Assert.False(result.HasNext);
    }

    // -----------------------------------------------------------------------------------

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();

        context.Venues.AddRange(
            new Venue { Name = "Workshop Room B", Address = "Teknopark Istanbul, Pendik", City = "Istanbul", Capacity = 40 },
            new Venue { Name = "Main Auditorium", Address = "Teknopark Istanbul, Pendik", City = "Istanbul", Capacity = 250 },
            new Venue { Name = "Rooftop Terrace", Address = "Kadikoy, Istanbul", City = "Istanbul", Capacity = 80 });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
