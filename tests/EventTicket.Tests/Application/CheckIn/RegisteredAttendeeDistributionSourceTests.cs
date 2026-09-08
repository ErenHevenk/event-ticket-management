using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.CheckIn;

public class RegisteredAttendeeDistributionSourceTests
{
    [Fact]
    public async Task Names_alone_are_not_charted()
    {
        await using var context = EventWorld.Create();
        var eventId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(id: eventId, organizerId: EventWorld.OrganizerId));
        var source = new RegisteredAttendeeDistributionSource(context);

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
        var source = new RegisteredAttendeeDistributionSource(context);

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
        var source = new RegisteredAttendeeDistributionSource(context);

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
        var source = new RegisteredAttendeeDistributionSource(context);

        var input = await source.GetAsync(eventId, CancellationToken.None);

        Assert.Equal([CollectedAttendeeMetric.Age], input.CollectedMetrics);
    }

    [Fact]
    public async Task Each_seat_still_held_becomes_one_snapshot_from_the_holder_account()
    {
        await using var context = EventWorld.Create();
        var eventId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(
            id: eventId,
            organizerId: EventWorld.OrganizerId,
            requiredFields: [AttendeeField.Gender, AttendeeField.DateOfBirth, AttendeeField.Nationality]));

        AddHolder(context, eventId, "alice@eventticket.local", TicketStatus.Active,
            Gender.Female, new DateOnly(1990, 1, 1), Nationality.Turkiye, idNumber: "11111111111");
        AddHolder(context, eventId, "bob@eventticket.local", TicketStatus.CheckedIn,
            Gender.Male, new DateOnly(1985, 6, 15), Nationality.UnitedKingdom, idNumber: "22222222222");
        AddHolder(context, eventId, "cancelled@eventticket.local", TicketStatus.Cancelled,
            Gender.PreferNotToSay, new DateOnly(2000, 1, 1), Nationality.Italia, idNumber: "33333333333");

        var source = new RegisteredAttendeeDistributionSource(context);
        var input = await source.GetAsync(eventId, CancellationToken.None);

        Assert.Equal(2, input.Attendees.Count);
        Assert.Contains(input.Attendees, row =>
            row.Gender == nameof(Gender.Female)
            && row.DateOfBirth == new DateOnly(1990, 1, 1)
            && row.Nationality == nameof(Nationality.Turkiye));
        Assert.Contains(input.Attendees, row =>
            row.Gender == nameof(Gender.Male)
            && row.DateOfBirth == new DateOnly(1985, 6, 15)
            && row.Nationality == nameof(Nationality.UnitedKingdom));
        Assert.DoesNotContain(input.Attendees, row => row.Gender == nameof(Gender.PreferNotToSay));
    }

    [Fact]
    public async Task A_holder_without_profile_fields_is_still_counted_with_nulls()
    {
        await using var context = EventWorld.Create();
        var eventId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(
            id: eventId,
            organizerId: EventWorld.OrganizerId,
            requiredFields: [AttendeeField.Gender]));

        AddHolder(context, eventId, "blank@eventticket.local", TicketStatus.Active,
            gender: null, dateOfBirth: null, nationality: null, idNumber: null);

        var source = new RegisteredAttendeeDistributionSource(context);
        var input = await source.GetAsync(eventId, CancellationToken.None);

        var attendee = Assert.Single(input.Attendees);
        Assert.Null(attendee.Gender);
        Assert.Null(attendee.DateOfBirth);
        Assert.Null(attendee.Nationality);
    }

    private static void AddHolder(
        EventTicket.Infrastructure.Persistence.ApplicationDbContext context,
        Guid eventId,
        string email,
        TicketStatus status,
        Gender? gender,
        DateOnly? dateOfBirth,
        Nationality? nationality,
        string? idNumber)
    {
        var userId = Guid.CreateVersion7();
        context.Users.Add(new User
        {
            Id = userId,
            Name = email,
            Email = email,
            PasswordHash = "hash",
            Role = UserRole.Participant,
            CreatedDate = EventWorld.Now,
            Gender = gender,
            DateOfBirth = dateOfBirth,
            Nationality = nationality,
            NationalIdNumber = idNumber
        });
        context.Tickets.Add(new Ticket
        {
            EventId = eventId,
            UserId = userId,
            TicketNumber = $"T-{userId:N}",
            QrToken = $"qr-{userId:N}",
            Status = status,
            CreatedDate = EventWorld.Now
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
