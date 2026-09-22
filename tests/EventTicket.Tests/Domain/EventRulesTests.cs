using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class EventRulesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(int hour) => Noon.AddHours(hour - 12);

    [Theory]
    [InlineData(1, true)]
    [InlineData(250, true)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    public void Capacity_is_a_positive_seat_count(int capacity, bool expected) =>
        Assert.Equal(expected, EventRules.IsCapacityValid(capacity));

    [Theory]
    [InlineData(100, 250, true)]
    [InlineData(250, 250, true)]
    [InlineData(251, 250, false)]
    public void An_event_never_exceeds_the_seats_the_venue_has(
        int eventCapacity,
        int venueCapacity,
        bool expected) =>
        Assert.Equal(expected, EventRules.FitsInVenue(eventCapacity, venueCapacity));

    [Theory]
    [InlineData(EventStatus.Draft, false)]
    // Registration being closed on a submitted event is not the same thing as it not being
    // seen. Showing it would put an event in front of participants that no Admin has decided
    // about, which is the whole of ADR-0016 undone from the reading side.
    [InlineData(EventStatus.PendingApproval, false)]
    [InlineData(EventStatus.Published, true)]
    [InlineData(EventStatus.RegistrationClosed, true)]
    [InlineData(EventStatus.Completed, true)]
    [InlineData(EventStatus.Cancelled, false)]
    public void A_draft_a_submission_and_a_cancelled_event_are_hidden_from_participants(
        EventStatus status, bool expected) =>
        Assert.Equal(expected, EventRules.IsVisibleToParticipants(status));

    [Theory]
    [InlineData(EventStatus.Draft, true)]
    [InlineData(EventStatus.PendingApproval, true)]
    [InlineData(EventStatus.Published, true)]
    [InlineData(EventStatus.RegistrationClosed, true)]
    [InlineData(EventStatus.Completed, true)]
    [InlineData(EventStatus.Cancelled, false)]
    public void A_cancelled_event_is_off_the_board_for_every_role(EventStatus status, bool expected) =>
        Assert.Equal(expected, EventRules.IsOnTheBoard(status));

    // --- venue occupancy ----------------------------------------------------------------

    [Theory]
    [InlineData(EventStatus.Draft, false)]
    [InlineData(EventStatus.Cancelled, false)]
    [InlineData(EventStatus.Published, true)]
    [InlineData(EventStatus.RegistrationClosed, true)]
    [InlineData(EventStatus.Completed, true)]
    public void A_draft_does_not_hold_the_room_and_neither_does_a_cancelled_event(
        EventStatus status,
        bool expected) =>
        Assert.Equal(expected, EventRules.HoldsTheVenue(status));

    // --- overlap ------------------------------------------------------------------------

    [Fact]
    public void Two_events_at_the_same_hours_overlap() =>
        Assert.True(EventRules.Overlaps(At(10), At(14), At(10), At(14)));

    [Fact]
    public void An_event_wholly_inside_another_overlaps() =>
        Assert.True(EventRules.Overlaps(At(9), At(18), At(12), At(13)));

    [Fact]
    public void A_partial_tail_overlaps() =>
        Assert.True(EventRules.Overlaps(At(10), At(14), At(13), At(16)));

    [Fact]
    public void Back_to_back_bookings_do_not_overlap()
    {
        // One ends exactly when the next begins. That is how a room is actually used, and
        // treating each range as half-open is what allows it.
        Assert.False(EventRules.Overlaps(At(10), At(12), At(12), At(14)));
        Assert.False(EventRules.Overlaps(At(12), At(14), At(10), At(12)));
    }

    [Fact]
    public void Separate_hours_do_not_overlap() =>
        Assert.False(EventRules.Overlaps(At(9), At(11), At(15), At(17)));

    [Fact]
    public void Overlap_does_not_care_which_range_is_given_first() =>
        Assert.Equal(
            EventRules.Overlaps(At(10), At(14), At(13), At(16)),
            EventRules.Overlaps(At(13), At(16), At(10), At(14)));

    // --- transitions --------------------------------------------------------------------

    [Theory]
    [InlineData(EventStatus.Draft, EventStatus.PendingApproval)]
    [InlineData(EventStatus.PendingApproval, EventStatus.Published)]
    [InlineData(EventStatus.PendingApproval, EventStatus.Draft)]
    [InlineData(EventStatus.PendingApproval, EventStatus.Cancelled)]
    [InlineData(EventStatus.Draft, EventStatus.Cancelled)]
    [InlineData(EventStatus.Published, EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Published, EventStatus.Completed)]
    [InlineData(EventStatus.Published, EventStatus.Cancelled)]
    [InlineData(EventStatus.RegistrationClosed, EventStatus.Completed)]
    [InlineData(EventStatus.RegistrationClosed, EventStatus.Cancelled)]
    public void The_lifecycle_allows_these(EventStatus from, EventStatus to) =>
        Assert.True(EventRules.CanTransitionTo(from, to));

    [Theory]
    [InlineData(EventStatus.Published, EventStatus.Draft)]
    [InlineData(EventStatus.RegistrationClosed, EventStatus.Published)]
    [InlineData(EventStatus.Completed, EventStatus.Published)]
    [InlineData(EventStatus.Completed, EventStatus.Cancelled)]
    [InlineData(EventStatus.Cancelled, EventStatus.Published)]
    [InlineData(EventStatus.Cancelled, EventStatus.Draft)]
    [InlineData(EventStatus.Draft, EventStatus.Completed)]
    [InlineData(EventStatus.Draft, EventStatus.RegistrationClosed)]
    // ADR-0016 in one line: nothing reaches the public without an Admin, and this is where
    // that is enforced rather than in a check somebody could forget to call.
    [InlineData(EventStatus.Draft, EventStatus.Published)]
    [InlineData(EventStatus.PendingApproval, EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.PendingApproval, EventStatus.Completed)]
    public void The_lifecycle_refuses_these(EventStatus from, EventStatus to) =>
        Assert.False(EventRules.CanTransitionTo(from, to));

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public void A_status_never_transitions_to_itself(EventStatus status) =>
        Assert.False(EventRules.CanTransitionTo(status, status));

    // --- editability and resizing -------------------------------------------------------

    [Theory]
    [InlineData(EventStatus.Draft, true)]
    [InlineData(EventStatus.Published, true)]
    [InlineData(EventStatus.RegistrationClosed, true)]
    [InlineData(EventStatus.Completed, false)]
    [InlineData(EventStatus.Cancelled, false)]
    public void A_finished_or_called_off_event_is_not_rewritten(EventStatus status, bool expected) =>
        Assert.Equal(expected, EventRules.IsEditable(status));

    [Theory]
    [InlineData(100, 40, true)]
    [InlineData(40, 40, true)]
    [InlineData(39, 40, false)]
    [InlineData(1, 0, true)]
    [InlineData(0, 0, false)]
    public void Capacity_never_drops_below_the_seats_already_held(
        int newCapacity,
        int seatsAlreadyHeld,
        bool expected) =>
        Assert.Equal(expected, EventRules.CanResizeTo(newCapacity, seatsAlreadyHeld));

    // --- schedule -----------------------------------------------------------------------

    [Fact]
    public void A_coherent_schedule_ends_after_it_starts_and_closes_registration_by_then() =>
        Assert.True(EventRules.HasCoherentSchedule(
            startDate: At(10), endDate: At(14),
            registrationStartDate: At(0), registrationEndDate: At(9)));

    [Fact]
    public void Registration_may_close_exactly_when_the_event_starts() =>
        Assert.True(EventRules.HasCoherentSchedule(
            startDate: At(10), endDate: At(14),
            registrationStartDate: At(0), registrationEndDate: At(10)));

    [Fact]
    public void An_event_cannot_end_before_it_starts() =>
        Assert.False(EventRules.HasCoherentSchedule(
            startDate: At(14), endDate: At(10),
            registrationStartDate: At(0), registrationEndDate: At(9)));

    [Fact]
    public void An_event_cannot_end_at_the_moment_it_starts() =>
        Assert.False(EventRules.HasCoherentSchedule(
            startDate: At(10), endDate: At(10),
            registrationStartDate: At(0), registrationEndDate: At(9)));

    [Fact]
    public void Registration_cannot_stay_open_past_the_start() =>
        Assert.False(EventRules.HasCoherentSchedule(
            startDate: At(10), endDate: At(14),
            registrationStartDate: At(0), registrationEndDate: At(11)));

    [Fact]
    public void The_registration_window_cannot_be_inverted() =>
        Assert.False(EventRules.HasCoherentSchedule(
            startDate: At(10), endDate: At(14),
            registrationStartDate: At(9), registrationEndDate: At(8)));

    [Theory]
    [InlineData(EventStatus.Draft, true)]
    [InlineData(EventStatus.PendingApproval, false)]
    [InlineData(EventStatus.Published, false)]
    [InlineData(EventStatus.RegistrationClosed, false)]
    [InlineData(EventStatus.Completed, false)]
    [InlineData(EventStatus.Cancelled, false)]
    public void The_required_attendee_details_are_fixed_the_moment_the_event_is_submitted(
        EventStatus status,
        bool mutable) =>
        Assert.Equal(mutable, EventRules.RequiredFieldsAreMutable(status));

    [Fact]
    public void A_published_event_is_still_editable_even_though_its_attendee_details_are_not()
    {
        // The two are deliberately different windows: a title can be fixed after tickets
        // exist, and the details those tickets carry cannot. A single predicate for both
        // would have to pick one of the two wrong answers.
        Assert.True(EventRules.IsEditable(EventStatus.Published));
        Assert.False(EventRules.RequiredFieldsAreMutable(EventStatus.Published));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(0.01, true)]
    [InlineData(150, true)]
    [InlineData(-0.01, false)]
    [InlineData(-1, false)]
    public void A_price_is_zero_or_more(decimal price, bool valid) =>
        Assert.Equal(valid, EventRules.IsPriceValid(price));

    [Fact]
    public void Zero_is_a_legal_price_where_zero_capacity_is_not()
    {
        // The two look like the same rule and are not. An event for nobody is refused; an
        // event that costs nothing is the normal case and what every row had before ADR-0020.
        Assert.True(EventRules.IsPriceValid(0));
        Assert.False(EventRules.IsCapacityValid(0));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0.01, true)]
    [InlineData(150, true)]
    public void Only_a_price_above_zero_makes_an_event_paid(decimal price, bool paid) =>
        Assert.Equal(paid, EventRules.IsPaid(price));
}
