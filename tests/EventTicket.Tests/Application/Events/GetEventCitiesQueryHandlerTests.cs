using EventTicket.Application.Features.Cities.Dtos;
using EventTicket.Application.Features.Events.Queries.GetEventCities;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// The provinces the events list's city filter offers.
///
/// The rule underneath is rule 1 again, and it bites more quietly here than on the list: a
/// draft is absent from the list either way, but its city appearing in the filter would say
/// that somebody is running something there.
/// </summary>
public class GetEventCitiesQueryHandlerTests
{
    private static readonly Guid AnkaraVenueId = Guid.CreateVersion7();
    private static readonly Guid IspartaVenueId = Guid.CreateVersion7();
    private static readonly Guid CanakkaleVenueId = Guid.CreateVersion7();

    [Fact]
    public async Task Offers_a_province_that_has_a_published_event()
    {
        await using var context = Arrange();
        context.Seed(EventWorld.NewEvent(
            venueId: AnkaraVenueId, status: EventStatus.Published, startHour: 9, endHour: 10));

        var result = await Handle(context);

        Assert.Equal(["Ankara"], result.Select(city => city.Name));
    }

    [Fact]
    public async Task Does_not_offer_a_province_whose_only_event_is_a_draft()
    {
        // The quiet half of rule 1. Nothing shows the draft, and the filter would still have
        // announced that something is being planned in Isparta.
        await using var context = Arrange();
        context.Seed(
            EventWorld.NewEvent(
                venueId: AnkaraVenueId, status: EventStatus.Published, startHour: 9, endHour: 10),
            EventWorld.NewEvent(
                venueId: IspartaVenueId, status: EventStatus.Draft, startHour: 11, endHour: 12));

        var result = await Handle(context);

        Assert.Equal(["Ankara"], result.Select(city => city.Name));
    }

    [Fact]
    public async Task Does_not_offer_a_province_whose_only_event_is_waiting_for_approval()
    {
        await using var context = Arrange();
        context.Seed(EventWorld.NewEvent(
            venueId: IspartaVenueId, status: EventStatus.PendingApproval, startHour: 9, endHour: 10));

        Assert.Empty(await Handle(context));
    }

    [Fact]
    public async Task Offers_a_province_once_however_many_events_are_on_there()
    {
        // It is a filter, not a count: the same province twice is a duplicate option.
        await using var context = Arrange();
        context.Seed(
            EventWorld.NewEvent(
                venueId: AnkaraVenueId, status: EventStatus.Published, startHour: 9, endHour: 10),
            EventWorld.NewEvent(
                venueId: AnkaraVenueId, status: EventStatus.Completed, startHour: 11, endHour: 12),
            EventWorld.NewEvent(
                venueId: AnkaraVenueId, status: EventStatus.RegistrationClosed, startHour: 13, endHour: 14));

        Assert.Equal(["Ankara"], (await Handle(context)).Select(city => city.Name));
    }

    [Fact]
    public async Task Answers_an_empty_list_rather_than_failing_when_nothing_is_on()
    {
        // A new installation, and the screen this feeds has to render on one.
        await using var context = Arrange();

        Assert.Empty(await Handle(context));
    }

    [Fact]
    public async Task Answers_in_the_canonical_list_order_whatever_order_the_events_arrive_in()
    {
        // The same order GET /api/cities answers in, whatever order the rows come back in.
        // Display order belongs to the caller - the list screen sorts with Turkish collation -
        // so this only has to be stable and to match the list the pickers already read.
        await using var context = Arrange();
        context.Seed(
            EventWorld.NewEvent(
                venueId: CanakkaleVenueId, status: EventStatus.Published, startHour: 9, endHour: 10),
            EventWorld.NewEvent(
                venueId: AnkaraVenueId, status: EventStatus.Published, startHour: 11, endHour: 12),
            EventWorld.NewEvent(
                venueId: IspartaVenueId, status: EventStatus.Published, startHour: 13, endHour: 14));

        var result = await Handle(context);

        // The ordinals the canonical list carries, not the Ministry plate codes - see the
        // note on CityDto.PlateCode.
        Assert.Equal([7, 22, 39], result.Select(city => city.PlateCode));
        Assert.Equal(["Ankara", "Çanakkale", "Isparta"], result.Select(city => city.Name));
    }

    [Fact]
    public async Task Carries_the_canonical_name_and_the_slug_the_pickers_match_on()
    {
        await using var context = Arrange();
        context.Seed(EventWorld.NewEvent(
            venueId: IspartaVenueId, status: EventStatus.Published, startHour: 9, endHour: 10));

        var isparta = Assert.Single(await Handle(context));

        // Isparta begins with a dotless I. Nothing here lower-cases a name - the slug comes from
        // the canonical list, which is where ADR-0210 put the folding rules once.
        Assert.Equal("Isparta", isparta.Name);
        Assert.Equal("isparta", isparta.Slug);
    }

    [Fact]
    public async Task Offers_exactly_the_provinces_the_visibility_rule_allows()
    {
        // The pin. This handler spells rule 1 out in a Where because a predicate does not
        // translate to SQL, exactly as GetPublicEventsQueryHandler does - so, exactly as there,
        // this walks every status and fails the moment the two copies disagree.
        await using var context = EventWorld.Create();

        var statuses = Enum.GetValues<EventStatus>();

        // One province per status, so a province in the answer names the status that put it there.
        var rooms = statuses
            .Select((status, index) => (Status: status, VenueId: Guid.CreateVersion7(),
                Province: TurkiyeProvinces.All[index]))
            .ToList();

        context.Venues.AddRange(rooms.Select(room => new Venue
        {
            Id = room.VenueId,
            Name = $"Room in {room.Province.Name}",
            Address = "Somewhere",
            City = room.Province.Name,
            Capacity = 100
        }));
        context.SaveChanges();
        context.ChangeTracker.Clear();

        context.Seed([.. rooms.Select((room, index) => EventWorld.NewEvent(
            title: $"Event in {room.Status}",
            status: room.Status,
            venueId: room.VenueId,
            startHour: index,
            endHour: index + 1))]);

        var offered = (await Handle(context)).Select(city => city.Name).Order().ToList();

        var allowed = rooms
            .Where(room => EventRules.IsVisibleToParticipants(room.Status))
            .Select(room => room.Province.Name)
            .Order()
            .ToList();

        Assert.Equal(allowed, offered);

        // Named rather than left to the comparison, because these two are the point of it.
        var hidden = rooms.Where(room => !EventRules.IsVisibleToParticipants(room.Status)).ToList();
        Assert.Equal(2, hidden.Count);
        foreach (var room in hidden)
        {
            Assert.DoesNotContain(room.Province.Name, offered);
        }
    }

    private static async Task<IReadOnlyList<CityDto>> Handle(ApplicationDbContext context) =>
        await new GetEventCitiesQueryHandler(context)
            .Handle(new GetEventCitiesQuery(), CancellationToken.None);

    /// <summary>Three more rooms, in three provinces the shared fixture does not use.</summary>
    private static ApplicationDbContext Arrange()
    {
        var context = EventWorld.Create();

        context.Venues.AddRange(
            new Venue { Id = AnkaraVenueId, Name = "Kizilay Sahne", Address = "Kizilay", City = "Ankara", Capacity = 200 },
            new Venue { Id = IspartaVenueId, Name = "Gul Salonu", Address = "Merkez", City = "Isparta", Capacity = 80 },
            new Venue { Id = CanakkaleVenueId, Name = "Truva Sahne", Address = "Merkez", City = "Çanakkale", Capacity = 120 });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
