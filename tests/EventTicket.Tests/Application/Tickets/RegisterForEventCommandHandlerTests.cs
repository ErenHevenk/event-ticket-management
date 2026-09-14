using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Tickets;
using EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// The row lock itself needs real PostgreSQL to prove - see docs/TESTING.md. What is provable
/// here, against the in-memory provider, is that the handler counts correctly and refuses for
/// the right reason once it has the lock.
/// </summary>
public class RegisterForEventCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Issues_a_ticket_when_the_event_is_open_and_a_seat_is_free()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal(EventId, result.EventId);
        Assert.Equal(TicketStatus.Active, result.Status);
        Assert.Equal("Software", result.EventCategory);
        // #198, caught by Eren's review of #206: this DTO is built in three places and only
        // one had a test pinning cover-not-poster. The fixture gives the event two different
        // URLs specifically so this can't pass on the wrong one by coincidence.
        Assert.Equal("https://cdn.example.com/events/cover.jpg", result.EventCoverImageUrl);
        Assert.StartsWith("EVT-", result.TicketNumber);
        Assert.Equal("Pat Participant", result.AttendeeName);
        Assert.Null(result.AttendeeIdNumberMasked);
        Assert.StartsWith("data:image/png;base64,", result.QrCodeImage);

        var stored = Assert.Single(context.Tickets);
        Assert.Equal(ParticipantId, stored.UserId);
        Assert.False(string.IsNullOrWhiteSpace(stored.QrToken));
    }

    [Fact]
    public async Task A_free_event_snapshots_zero_as_the_price_paid_and_no_purchase_reference()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0, price: 0m);
        var handler = HandlerFor(context);

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal(0m, result.PricePaid);
        Assert.Null(result.PurchaseId);

        var stored = Assert.Single(context.Tickets);
        Assert.Equal(0m, stored.PricePaid);
        Assert.Null(stored.PurchaseId);
    }

    [Fact]
    public async Task Refuses_registration_for_a_priced_event()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0, price: 250m);
        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal("This event is not free. Buy a ticket from checkout.", exception.Message);
        Assert.Equal(TicketErrorCodes.EventNotFree, exception.ErrorCode);
        Assert.Empty(context.Tickets);
    }

    [Fact]
    public async Task Refuses_registration_when_the_profile_is_incomplete()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var participant = context.Users.Single(user => user.Id == ParticipantId);
        participant.DateOfBirth = null;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal("Complete your profile before registering for an event.", exception.Message);
        Assert.Empty(context.Tickets);
    }

    // --- ADR-0022: nationality and the ID number are only asked for when the event does ------

    [Fact]
    public async Task Registers_without_nationality_or_an_id_number_when_the_event_does_not_ask_for_them()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        var attendee = new AttendeeDetails("Pat", "Participant", null, null, null, null);

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, [attendee]), CancellationToken.None));

        Assert.Equal(TicketStatus.Active, result.Status);
    }

    [Fact]
    public async Task Refuses_registration_when_the_event_asks_for_nationality_and_the_attendee_lacks_it()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.Nationality]);
        var handler = HandlerFor(context);

        var attendee = new AttendeeDetails("Pat", "Participant", null, null, null, null);

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, [attendee]), CancellationToken.None));

        Assert.Equal(
            "This event also asks for a nationality for this registration. Add it before registering.",
            exception.Message);
        Assert.Equal(TicketErrorCodes.MissingRequiredAttendeeField, exception.ErrorCode);
        Assert.Empty(context.Tickets);
    }

    [Fact]
    public async Task Refuses_registration_when_the_event_asks_for_an_id_number_and_the_attendee_lacks_it()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.IdNumber]);
        var handler = HandlerFor(context);

        var attendee = new AttendeeDetails("Pat", "Participant", null, null, Nationality.Turkiye, "   ");

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, [attendee]), CancellationToken.None));

        Assert.Equal(
            "This event also asks for a national ID or passport number for this registration. "
                + "Add it before registering.",
            exception.Message);
    }

    [Fact]
    public async Task Names_both_fields_when_the_event_asks_for_both_and_the_attendee_has_neither()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.Nationality, AttendeeField.IdNumber]);
        var handler = HandlerFor(context);

        var attendee = new AttendeeDetails("Pat", "Participant", null, null, null, null);

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, [attendee]), CancellationToken.None));

        Assert.Equal(
            "This event also asks for a nationality and a national ID or passport number for "
                + "this registration. Add it before registering.",
            exception.Message);
    }

    [Fact]
    public async Task Registers_when_the_event_asks_for_nationality_and_the_attendee_has_it()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.Nationality, AttendeeField.IdNumber]);
        var handler = HandlerFor(context);

        var attendee = new AttendeeDetails(
            "Pat", "Participant", null, null, Nationality.Turkiye, "12345678901");

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, [attendee]), CancellationToken.None));

        Assert.Equal(TicketStatus.Active, result.Status);
    }

    [Fact]
    public async Task Names_the_second_attendee_when_the_first_of_the_party_has_what_the_event_asks_for()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.Nationality]);
        var handler = HandlerFor(context);

        var attendees = new[]
        {
            new AttendeeDetails("Pat", "Participant", null, null, Nationality.Turkiye, null),
            new AttendeeDetails("Friend", "One", null, null, null, null),
        };

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, attendees), CancellationToken.None));

        Assert.Equal(
            "This event also asks for a nationality for attendee 2. Add it before registering.",
            exception.Message);
    }

    // --- #155: the caller's own synthesized entry reads their profile, a sent one never does -

    [Fact]
    public async Task No_attendees_body_when_the_event_asks_for_an_id_number_the_profile_already_has()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.IdNumber]);
        var handler = HandlerFor(context);

        var tickets = await handler.Handle(
            new RegisterForEventCommand(EventId, []), CancellationToken.None);

        Assert.Single(tickets);
    }

    [Fact]
    public async Task No_attendees_body_when_the_event_asks_for_a_nationality_the_profile_already_has()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.Nationality]);
        var handler = HandlerFor(context);

        var tickets = await handler.Handle(
            new RegisterForEventCommand(EventId, []), CancellationToken.None);

        Assert.Single(tickets);
    }

    [Fact]
    public async Task The_profile_values_are_snapshotted_onto_the_ticket_not_merely_waved_past_the_check()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.Nationality, AttendeeField.IdNumber]);
        var handler = HandlerFor(context);

        var tickets = await handler.Handle(
            new RegisterForEventCommand(EventId, []), CancellationToken.None);

        // ADR-0306: a ticket is a snapshot and is never read back from User, so an event that
        // asked for these has to find them on the ticket itself.
        Assert.Equal(Nationality.Turkiye, tickets[0].AttendeeNationality);
        Assert.Equal("••••8901", tickets[0].AttendeeIdNumberMasked);

        var stored = Assert.Single(context.Tickets);
        Assert.Equal("12345678901", stored.AttendeeIdNumber);
    }

    [Fact]
    public async Task Only_the_fields_this_event_asked_for_are_taken_from_the_profile()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.Nationality]);
        var handler = HandlerFor(context);

        var tickets = await handler.Handle(
            new RegisterForEventCommand(EventId, []), CancellationToken.None);

        // The fixture's participant holds both. This event asked for one of them, so ADR-0019
        // §5 says the other is not collected and never stored - the profile having it is not
        // what causes it to be written down, the organizer's selection is.
        Assert.Equal(Nationality.Turkiye, tickets[0].AttendeeNationality);
        Assert.Null(tickets[0].AttendeeIdNumberMasked);
        Assert.Null(Assert.Single(context.Tickets).AttendeeIdNumber);
    }

    [Fact]
    public async Task A_sent_attendee_is_never_filled_in_from_the_callers_profile()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.IdNumber]);
        var handler = HandlerFor(context);

        // A friend, sent explicitly, with no ID number of their own. The caller's profile holds
        // one - and it must not be borrowed for somebody else's ticket, which is the whole
        // reason attendee details exist separately from the account (#78).
        var friend = new AttendeeDetails("Friend", "One", null, null, null, null);

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, [friend]), CancellationToken.None));

        Assert.Equal(
            "This event also asks for a national ID or passport number for this registration. "
                + "Add it before registering.",
            exception.Message);
        Assert.Empty(context.Tickets);
    }

    [Fact]
    public async Task The_fallback_does_not_reach_a_party_the_caller_sent_alongside_themselves()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            requiredFields: [AttendeeField.IdNumber]);
        var handler = HandlerFor(context);

        // Sending yourself explicitly is still sending, so nothing is filled in for either
        // entry - the handler cannot tell which of a sent party is the account holder.
        var attendees = new[]
        {
            new AttendeeDetails("Pat", "Participant", null, null, null, "12345678901"),
            new AttendeeDetails("Friend", "One", null, null, null, null),
        };

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, attendees), CancellationToken.None));

        Assert.Equal(
            "This event also asks for a national ID or passport number for attendee 2. "
                + "Add it before registering.",
            exception.Message);
    }

    [Fact]
    public async Task Refuses_registration_once_capacity_is_full()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Single(context.Tickets);
        Assert.Equal("This event is fully booked.", exception.Message);

        // register-button.ts reads this code (#186) to decide whether to offer the waitlist
        // instead of a generic refusal - the message is free to reword without disturbing it.
        Assert.Equal(TicketErrorCodes.FullyBooked, exception.ErrorCode);
    }

    [Fact]
    public async Task Refuses_registration_outside_the_window_with_its_own_code()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            registrationEndDate: FakeClock.DefaultNow.AddDays(-1));
        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal("Registration is not open for this event.", exception.Message);
        Assert.Equal(TicketErrorCodes.RegistrationNotOpen, exception.ErrorCode);
    }

    [Fact]
    public async Task A_cancelled_ticket_does_not_count_against_capacity()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = Guid.CreateVersion7(),
            TicketNumber = "EVT-2026-000001",
            QrToken = "existing-cancelled-token",
            Status = TicketStatus.Cancelled,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal(TicketStatus.Active, result.Status);
    }

    [Fact]
    public async Task A_second_registration_for_the_same_event_is_now_allowed_up_to_the_cap()
    {
        // Rule 5 changed shape (ADR-0306): one account may hold several tickets for the same
        // event now, so what used to be "already registered" is a live-and-well second ticket
        // as long as the ten-cap has room.
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = ParticipantId,
            TicketNumber = "EVT-2026-000001",
            QrToken = "already-registered-token",
            Status = TicketStatus.Active,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal(TicketStatus.Active, result.Status);
        Assert.Equal(2, context.Tickets.Count());
    }

    [Fact]
    public async Task Refuses_a_registration_that_would_pass_the_ten_ticket_personal_cap()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        for (var i = 0; i < 10; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = ParticipantId,
                TicketNumber = $"EVT-2026-10000{i}",
                QrToken = $"already-held-{i}",
                Status = TicketStatus.Active,
                CreatedDate = FakeClock.DefaultNow
            });
        }
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal(TicketErrorCodes.PersonalCapExceeded, exception.ErrorCode);
        Assert.Equal(10, context.Tickets.Count());
    }

    [Fact]
    public async Task A_cancelled_ticket_does_not_count_against_the_personal_cap()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        for (var i = 0; i < 10; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = ParticipantId,
                TicketNumber = $"EVT-2026-20000{i}",
                QrToken = $"cancelled-{i}",
                Status = TicketStatus.Cancelled,
                CreatedDate = FakeClock.DefaultNow
            });
        }
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal(TicketStatus.Active, result.Status);
    }

    [Fact]
    public async Task Registering_several_attendees_at_once_issues_one_ticket_each_snapshotted_separately()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        var attendees = new[]
        {
            new AttendeeDetails("Pat", "Participant", new DateOnly(1995, 4, 1), Gender.Female, Nationality.UnitedKingdom, "AB123456"),
            new AttendeeDetails("Friend", "One", null, null, null, null)
        };

        var result = await handler.Handle(
            new RegisterForEventCommand(EventId, attendees), CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal("Pat Participant", result[0].AttendeeName);
        Assert.Equal(new DateOnly(1995, 4, 1), result[0].AttendeeDateOfBirth);
        Assert.Equal(Gender.Female, result[0].AttendeeGender);
        Assert.Equal(Nationality.UnitedKingdom, result[0].AttendeeNationality);
        // Masked, last four only - the raw value never reaches the DTO.
        Assert.Equal("••••3456", result[0].AttendeeIdNumberMasked);
        Assert.Equal("Friend One", result[1].AttendeeName);
        Assert.Null(result[1].AttendeeIdNumberMasked);
        Assert.Equal(2, context.Tickets.Count());
        Assert.Equal(2, context.Tickets.Select(ticket => ticket.TicketNumber).Distinct().Count());
    }

    [Fact]
    public async Task Two_attendees_in_the_same_party_never_draw_the_same_ticket_number()
    {
        // Neither attendee is saved yet when the second one draws, so a check against the
        // database alone cannot see the first - this needs TicketIssuer's own .Local check.
        // The generator returns the same candidate twice in a row, forcing exactly that
        // collision, then a fresh value on the retry.
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(
            context, new FakeTicketNumberGenerator("EVT-2026-800000", "EVT-2026-800000", "EVT-2026-800001"));
        var attendees = new[]
        {
            new AttendeeDetails("A", "One", null, null, null, null),
            new AttendeeDetails("B", "Two", null, null, null, null)
        };

        var result = await handler.Handle(new RegisterForEventCommand(EventId, attendees), CancellationToken.None);

        Assert.Equal("EVT-2026-800000", result[0].TicketNumber);
        Assert.Equal("EVT-2026-800001", result[1].TicketNumber);
    }

    [Fact]
    public async Task Refuses_two_attendees_in_the_same_party_with_the_same_details()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);
        var attendees = new[]
        {
            new AttendeeDetails("Pat", "Participant", null, null, null, null),
            new AttendeeDetails("pat", "participant", null, null, null, null)
        };

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, attendees), CancellationToken.None));

        Assert.Equal(TicketErrorCodes.DuplicateAttendee, exception.ErrorCode);
        Assert.Empty(context.Tickets);
    }

    [Fact]
    public async Task Refuses_registering_the_same_attendee_details_again_for_the_same_event()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);
        var attendee = new AttendeeDetails("Pat", "Participant", new DateOnly(1995, 4, 1), Gender.Female, null, null);

        await handler.Handle(new RegisterForEventCommand(EventId, [attendee]), CancellationToken.None);
        context.ChangeTracker.Clear();

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, [attendee]), CancellationToken.None));

        Assert.Equal(TicketErrorCodes.DuplicateAttendee, exception.ErrorCode);
        Assert.Equal(1, context.Tickets.Count(ticket => ticket.Status != TicketStatus.Cancelled));
    }

    [Fact]
    public async Task Registering_a_party_that_would_exceed_the_personal_cap_issues_no_tickets_at_all()
    {
        // All-or-none: a party that fails the check must not leave some of its tickets behind.
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        for (var i = 0; i < 8; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = ParticipantId,
                TicketNumber = $"EVT-2026-30000{i}",
                QrToken = $"already-held-{i}",
                Status = TicketStatus.Active,
                CreatedDate = FakeClock.DefaultNow
            });
        }
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);
        var threeMoreAttendees = new[]
        {
            new AttendeeDetails("A", "One", null, null, null, null),
            new AttendeeDetails("B", "Two", null, null, null, null),
            new AttendeeDetails("C", "Three", null, null, null, null)
        };

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, threeMoreAttendees), CancellationToken.None));

        Assert.Equal(8, context.Tickets.Count());
    }

    [Fact]
    public async Task Refuses_a_party_that_does_not_fit_the_remaining_seats_without_touching_the_fully_booked_message()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 5, existingActiveTickets: 3);
        var handler = HandlerFor(context);
        var threeAttendees = new[]
        {
            new AttendeeDetails("A", "One", null, null, null, null),
            new AttendeeDetails("B", "Two", null, null, null, null),
            new AttendeeDetails("C", "Three", null, null, null, null)
        };

        var exception = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, threeAttendees), CancellationToken.None));

        Assert.Equal(TicketErrorCodes.NotEnoughSeatsForParty, exception.ErrorCode);
        Assert.NotEqual("This event is fully booked.", exception.Message);
        Assert.Equal(3, context.Tickets.Count());
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Refuses_registration_when_the_event_is_not_published(EventStatus status)
    {
        await using var context = Arrange(status, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Empty(context.Tickets);
    }

    [Fact]
    public async Task Refuses_registration_once_the_window_has_closed()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            registrationEndDate: FakeClock.DefaultNow.AddDays(-1));
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new RegisterForEventCommand(Guid.CreateVersion7(), []), CancellationToken.None));
    }

    [Fact]
    public async Task Draws_again_when_the_ticket_number_is_already_taken()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = Guid.CreateVersion7(),
            TicketNumber = "EVT-2026-000001",
            QrToken = "someone-elses-token",
            Status = TicketStatus.Active,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // The generator draws the number already in use first, then a fresh one.
        var handler = HandlerFor(
            context, new FakeTicketNumberGenerator("EVT-2026-000001", "EVT-2026-000002"));

        var result = Assert.Single(
            await handler.Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal("EVT-2026-000002", result.TicketNumber);
    }

    [Fact]
    public async Task Gives_up_after_exhausting_its_attempts_at_a_unique_ticket_number()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = Guid.CreateVersion7(),
            TicketNumber = "EVT-2026-000001",
            QrToken = "someone-elses-token",
            Status = TicketStatus.Active,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // A single value repeats forever, so every draw collides with the seeded ticket.
        var handler = HandlerFor(context, new FakeTicketNumberGenerator("EVT-2026-000001"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new RegisterForEventCommand(EventId, []), CancellationToken.None));
    }

    // --- the capacity check is serialized, not only made ---------------------------------

    [Fact]
    public async Task Registering_takes_the_lock_on_the_event_and_commits_it()
    {
        // ADR-0300's guarantee, asserted rather than assumed. The fake used to be a no-op,
        // so nothing here noticed whether the handler asked for the lock at all; folding the
        // two locks into one counting fake is what makes this cheap to say.
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var rowLock = new FakeRowLock();

        await HandlerFor(context, rowLock: rowLock)
            .Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None);

        Assert.Equal(EventId, Assert.Single(rowLock.LockedEvents));
        Assert.Empty(rowLock.LockedVenues);
        Assert.Equal(1, rowLock.Commits);
    }

    [Fact]
    public async Task A_refused_registration_holds_the_lock_but_never_commits_it()
    {
        // Not committing is what rolls the transaction back, so a refusal must not commit.
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var rowLock = new FakeRowLock();

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context, rowLock: rowLock)
                .Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Single(rowLock.LockedEvents);
        Assert.Equal(0, rowLock.Commits);
    }

    // --- the audit trail -------------------------------------------------------------------

    [Fact]
    public async Task Records_the_registration_in_the_audit_trail()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var auditTrail = new AuditTrail();

        var result = Assert.Single(await HandlerFor(context, auditTrail: auditTrail)
            .Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("TicketRegistered", recorded.Action);
        Assert.Equal("Ticket", recorded.EntityName);
        Assert.Equal(result.Id, recorded.EntityId);
    }

    [Fact]
    public async Task Records_one_audit_entry_per_ticket_when_several_attendees_register_at_once()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var auditTrail = new AuditTrail();
        var attendees = new[]
        {
            new AttendeeDetails("A", "One", null, null, null, null),
            new AttendeeDetails("B", "Two", null, null, null, null)
        };

        var result = await HandlerFor(context, auditTrail: auditTrail)
            .Handle(new RegisterForEventCommand(EventId, attendees), CancellationToken.None);

        Assert.Equal(2, auditTrail.Entries.Count);
        Assert.All(auditTrail.Entries, entry => Assert.Equal("TicketRegistered", entry.Action));
        Assert.Equal(
            result.Select(ticket => (Guid?)ticket.Id).OrderBy(id => id),
            auditTrail.Entries.Select(entry => entry.EntityId).OrderBy(id => id));
    }

    [Fact]
    public async Task Records_nothing_when_registration_is_refused()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context, auditTrail: auditTrail)
                .Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    // --- the confirmation email -------------------------------------------------------------

    [Fact]
    public async Task Emails_the_registrant_a_link_to_their_new_ticket()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var emailSender = Substitute.For<IEmailSender>();

        var result = await HandlerFor(context, emailSender: emailSender)
            .Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None);
        var ticket = Assert.Single(result);

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "participant@eventticket.local"
                && message.Body.Contains(ticket.TicketNumber)
                && message.Body.Contains($"http://localhost:4200/tickets/{ticket.Id}")
                // Not the waitlist-promotion wording - direct registration is not a promotion.
                && !message.Body.Contains("waitlist")),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// The case the single-ticket test above cannot reach: BuildForRegistration takes the
    /// whole party (ADR-0306/ADR-0308), and this is what proves it is actually called that
    /// way rather than with one ticket picked out of the list.
    /// </summary>
    [Fact]
    public async Task Emails_one_message_naming_every_ticket_when_registering_friends()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var emailSender = Substitute.For<IEmailSender>();

        var result = await HandlerFor(context, emailSender: emailSender)
            .Handle(
                new RegisterForEventCommand(EventId, [Attendee("A"), Attendee("B")]),
                CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal(2, result.Select(ticket => ticket.TicketNumber).Distinct().Count());

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message => result.All(ticket => message.Body.Contains(ticket.TicketNumber))),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Sends_no_email_when_registration_is_refused()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var emailSender = Substitute.For<IEmailSender>();

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context, emailSender: emailSender)
                .Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Every refusal that is <i>about the event</i> names it, so a checkout registering a cart
    /// of several events in one call can point at the line that failed rather than saying that
    /// something went wrong somewhere. Registering for one event does not need this - the
    /// caller put the id in the URL - which is exactly why it is easy to leave out until a
    /// multi-line caller exists.
    /// </summary>
    [Fact]
    public async Task Every_refusal_about_the_event_carries_its_id()
    {
        // Each case is arranged to reach a different one of the five throws.
        var cases = new (string Name, Func<Task<ConflictException>> Act)[]
        {
            ("registration is not open", () => RefusalFrom(
                Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0,
                    registrationEndDate: FakeClock.DefaultNow.AddDays(-1)),
                [])),

            ("the event is priced", () => RefusalFrom(
                Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0, price: 250m),
                [])),

            ("fully booked", () => RefusalFrom(
                Arrange(EventStatus.Published, capacity: 3, existingActiveTickets: 3),
                [])),

            ("not enough seats for the party", () => RefusalFrom(
                Arrange(EventStatus.Published, capacity: 5, existingActiveTickets: 3),
                [Attendee("A"), Attendee("B"), Attendee("C")])),

            ("already at the personal cap", () => RefusalFrom(
                AtThePersonalCap(),
                [Attendee("A")])),
        };

        foreach (var (name, act) in cases)
        {
            var exception = await act();

            Assert.True(
                exception.Extensions.ContainsKey("eventId"),
                $"the '{name}' refusal does not say which event it was about");
            Assert.Equal(EventId, exception.Extensions["eventId"]);
        }
    }

    /// <summary>
    /// And the one that is not. The profile gate is a fact about the caller, not about any
    /// event - it is checked before the lock is even taken, and in a multi-line checkout it
    /// refuses the whole purchase rather than one line. Attaching an id here would tell a
    /// screen to put "complete your profile" against a single row, which is a lie about which
    /// rows are affected.
    /// </summary>
    [Fact]
    public async Task The_profile_gate_names_no_event_because_it_is_not_about_one()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var participant = context.Users.Single(user => user.Id == ParticipantId);
        participant.DateOfBirth = null;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var exception = await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context)
            .Handle(new RegisterForEventCommand(EventId, []), CancellationToken.None));

        Assert.Equal("Complete your profile before registering for an event.", exception.Message);
        Assert.Empty(exception.Extensions);
    }

    [Fact]
    public async Task Naming_the_event_does_not_disturb_the_error_code_a_caller_already_branches_on()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 5, existingActiveTickets: 3);

        var exception = await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context)
            .Handle(
                new RegisterForEventCommand(EventId, [Attendee("A"), Attendee("B"), Attendee("C")]),
                CancellationToken.None));

        Assert.Equal(TicketErrorCodes.NotEnoughSeatsForParty, exception.ErrorCode);
        Assert.Equal(EventId, exception.Extensions["eventId"]);
    }

    // -----------------------------------------------------------------------------------

    private static AttendeeDetails Attendee(string firstName) =>
        new(firstName, "Probe", null, null, null, null);

    /// <summary>An event with plenty of room, where the caller already holds all ten.</summary>
    private static ApplicationDbContext AtThePersonalCap()
    {
        var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);

        for (var i = 0; i < TicketRules.MaxTicketsPerPersonPerEvent; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = ParticipantId,
                TicketNumber = $"EVT-2026-2000{i:D2}",
                QrToken = $"at-the-cap-{i}",
                Status = TicketStatus.Active,
                CreatedDate = FakeClock.DefaultNow
            });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }

    private static async Task<ConflictException> RefusalFrom(
        ApplicationDbContext context, AttendeeDetails[] attendees)
    {
        await using (context)
        {
            return await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context)
                .Handle(new RegisterForEventCommand(EventId, attendees), CancellationToken.None));
        }
    }

    private static RegisterForEventCommandHandler HandlerFor(
        ApplicationDbContext context,
        FakeTicketNumberGenerator? ticketNumberGenerator = null,
        FakeRowLock? rowLock = null,
        AuditTrail? auditTrail = null,
        IEmailSender? emailSender = null)
    {
        var appUrls = Substitute.For<IAppUrlProvider>();
        appUrls.FrontendBaseUrl.Returns("http://localhost:4200");

        return new(context,
            new FakeCurrentUser(ParticipantId, UserRole.Participant),
            new FakeClock(),
            rowLock ?? new FakeRowLock(),
            new FakeQrCodeGenerator(),
            ticketNumberGenerator ?? new FakeTicketNumberGenerator(),
            auditTrail ?? new AuditTrail(),
            emailSender ?? Substitute.For<IEmailSender>(),
            appUrls);
    }

    private static ApplicationDbContext Arrange(
        EventStatus eventStatus,
        int capacity,
        int existingActiveTickets,
        DateTimeOffset? registrationEndDate = null,
        decimal price = 0m,
        IReadOnlyList<AttendeeField>? requiredFields = null)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User
            {
                Id = ParticipantId,
                Name = "Pat Participant",
                Email = "participant@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Participant,
                CreatedDate = now,
                // Complete on purpose: every test in this file is about capacity, status and
                // the lock, not the #76 gate - that gets its own arrange below.
                DateOfBirth = new DateOnly(1995, 6, 1),
                Gender = Gender.PreferNotToSay,
                Nationality = Nationality.Turkiye,
                NationalIdNumber = "12345678901",
            },
            new User
            {
                Id = OrganizerId,
                Name = "Olivia Organizer",
                Email = "organizer@eventticket.local",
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
            Capacity = 500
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
            Capacity = capacity,
            Price = price,
            Status = eventStatus,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(10).AddHours(4),
            RegistrationStartDate = now.AddDays(-10),
            RegistrationEndDate = registrationEndDate ?? now.AddDays(5),
            CreatedDate = now.AddDays(-20)
        });

        foreach (var field in requiredFields ?? [])
        {
            context.EventRequiredFields.Add(new EventRequiredField { EventId = EventId, Field = field });
        }

        for (var i = 0; i < existingActiveTickets; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = Guid.CreateVersion7(),
                TicketNumber = $"EVT-2026-{i:D6}",
                QrToken = $"seed-token-{i}",
                Status = TicketStatus.Active,
                CreatedDate = now
            });
        }

        context.SaveChanges();

        // Nothing tracked from the arrange step, so the handler reads the way it would in a
        // fresh request rather than from a warm change tracker.
        context.ChangeTracker.Clear();

        return context;
    }
}
