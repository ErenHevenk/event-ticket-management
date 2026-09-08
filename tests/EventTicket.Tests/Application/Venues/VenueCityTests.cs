using EventTicket.Application.Features.Cities.Queries.GetCities;
using EventTicket.Application.Features.Events.Queries.GetPublicEvents;
using EventTicket.Application.Features.Venues.Commands.CreateVenue;
using EventTicket.Application.Features.Venues.Commands.UpdateVenue;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Venues;

/// <summary>
/// A venue's city is one of the 81 provinces (ADR-0210), and this is the write side of that:
/// what the validator refuses, and what actually reaches the column when it does not.
///
/// The column is what everything else reads - the events filter, the ticket, the export - so a
/// venue stored as "istanbul" beside one stored as "İstanbul" is two cities to every one of
/// them. Canonicalising on the way in is what stops that, and the foreign key is what makes it
/// impossible rather than merely intended.
/// </summary>
public class VenueCityTests
{
    // --- the validator ----------------------------------------------------------------------

    [Theory]
    [InlineData("İstanbul")]
    [InlineData("istanbul")]
    [InlineData("ISTANBUL")]
    [InlineData("Ankara")]
    [InlineData("Iğdır")]
    [InlineData("IĞDIR")]
    [InlineData("Şanlıurfa")]
    [InlineData("sanliurfa")]
    [InlineData("Afyonkarahisar")]
    public void Any_spelling_of_a_province_is_accepted(string city)
    {
        var result = new CreateVenueCommandValidator()
            .Validate(new CreateVenueCommand("Hall", "Somewhere", city, 100));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Atlantis")]
    [InlineData("advad")]
    [InlineData("Konyaaltı")]
    [InlineData("Istanbul, Türkiye")]
    public void A_city_that_names_no_province_is_refused(string city)
    {
        // The demo database held "advad" for weeks. Konyaaltı is the interesting one: a real
        // place, a district of Antalya, and still not a province.
        var result = new CreateVenueCommandValidator()
            .Validate(new CreateVenueCommand("Hall", "Somewhere", city, 100));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateVenueCommand.City));
    }

    [Fact]
    public void An_empty_city_is_still_reported_as_missing_rather_than_as_wrong()
    {
        // Two different problems and two different messages. "City is required" tells somebody
        // to fill the box; "'x' is not one of the 81 provinces" tells them the box is wrong.
        var result = new CreateVenueCommandValidator()
            .Validate(new CreateVenueCommand("Hall", "Somewhere", "  ", 100));

        Assert.False(result.IsValid);
        Assert.DoesNotContain(result.Errors, error => error.ErrorMessage.Contains("81 provinces"));
    }

    [Theory]
    [InlineData("Atlantis")]
    [InlineData("advad")]
    public void The_same_rule_guards_an_update(string city)
    {
        // A venue that was created correctly can still be edited into nonsense, so the second
        // door needs the same lock. This is the pairing #116 was about: a decision applied
        // where a value is first chosen and nowhere else.
        var result = new UpdateVenueCommandValidator()
            .Validate(new UpdateVenueCommand(Guid.CreateVersion7(), "Hall", "Somewhere", city, 100));

        Assert.False(result.IsValid);
    }

    // --- what reaches the column --------------------------------------------------------------

    [Theory]
    [InlineData("istanbul")]
    [InlineData("ISTANBUL")]
    [InlineData("  Istanbul  ")]
    public async Task The_canonical_spelling_is_stored_whatever_was_typed(string typed)
    {
        await using var context = EventWorld.Create();

        var result = await new CreateVenueCommandHandler(context)
            .Handle(new CreateVenueCommand("New Hall", "Somewhere", typed, 100), CancellationToken.None);

        Assert.Equal("İstanbul", result.City);
        Assert.Equal("İstanbul", context.Venues.Single(venue => venue.Name == "New Hall").City);
    }

    [Fact]
    public async Task Two_venues_typed_differently_end_up_in_one_city()
    {
        // The whole point. Stored as typed, these are two cities to every filter, every group-by
        // and every dropdown that reads the column.
        await using var context = EventWorld.Create();
        var handler = new CreateVenueCommandHandler(context);

        await handler.Handle(new CreateVenueCommand("A", "Somewhere", "izmir", 10), CancellationToken.None);
        await handler.Handle(new CreateVenueCommand("B", "Somewhere", "İZMİR", 20), CancellationToken.None);

        var cities = context.Venues
            .Where(venue => venue.Name == "A" || venue.Name == "B")
            .Select(venue => venue.City)
            .Distinct()
            .ToList();

        Assert.Equal(["İzmir"], cities);
    }

    // --- the events filter --------------------------------------------------------------------

    [Theory]
    [InlineData("İstanbul")]
    [InlineData("istanbul")]
    [InlineData("ISTANBUL")]
    [InlineData("Istanbul")]
    public async Task The_events_filter_finds_the_same_events_for_every_spelling(string city)
    {
        // #97 documented `city=Istanbul`, and links written against it are in the wild. They
        // keep working because the query resolves the spelling rather than comparing it.
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "In Istanbul", status: EventStatus.Published));

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(City: city, PageSize: 100), CancellationToken.None);

        Assert.Equal("In Istanbul", Assert.Single(result.Items).Title);
    }

    [Fact]
    public async Task A_province_with_no_venue_is_an_empty_page_rather_than_an_error()
    {
        // Ankara is a real province with nothing scheduled in it. That is an answer, not a
        // mistake, so it is not refused the way Atlantis is.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(status: EventStatus.Published));

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(City: "Ankara"), CancellationToken.None);

        Assert.Empty(result.Items);
    }

    [Theory]
    [InlineData("Atlantis")]
    [InlineData("Konyaaltı")]
    public void A_filter_on_something_that_is_not_a_province_is_refused(string city)
    {
        // Refused rather than answered with an empty page, the same as an inverted date or
        // price range: no event can ever be in Atlantis, so an empty list would read as an
        // answer instead of a typo.
        var result = new GetPublicEventsQueryValidator().Validate(new GetPublicEventsQuery(City: city));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void No_city_at_all_is_still_accepted()
    {
        var result = new GetPublicEventsQueryValidator().Validate(new GetPublicEventsQuery());

        Assert.True(result.IsValid);
    }

    // --- the list the pickers read ------------------------------------------------------------

    [Fact]
    public async Task The_endpoint_offers_all_eighty_one_in_plate_code_order()
    {
        var cities = await new GetCitiesQueryHandler().Handle(new GetCitiesQuery(), CancellationToken.None);

        Assert.Equal(81, cities.Count);
        Assert.Equal("Adana", cities[0].Name);
        Assert.Equal(1, cities[0].PlateCode);
        Assert.Equal("Zonguldak", cities[80].Name);
        Assert.Equal(81, cities[80].PlateCode);
    }

    [Fact]
    public async Task Everything_the_endpoint_offers_is_something_the_validator_accepts()
    {
        // The picker and the rule have to agree, or a screen offers a value the API refuses.
        // They read the same list today; this is what notices if one of them stops.
        var cities = await new GetCitiesQueryHandler().Handle(new GetCitiesQuery(), CancellationToken.None);

        foreach (var city in cities)
        {
            var result = new CreateVenueCommandValidator()
                .Validate(new CreateVenueCommand("Hall", "Somewhere", city.Name, 100));

            Assert.True(result.IsValid, $"the picker offers {city.Name}, which the validator refuses");
            Assert.Equal(city.Name, TurkiyeProvinces.CanonicalName(city.Name));
        }
    }
}
