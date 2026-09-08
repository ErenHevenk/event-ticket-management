using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// The real implementation behind Intern 4's dashboard charts (#79), replacing
/// <c>EmptyAttendeeDistributionSource</c> now that both halves it waited on exist.
/// </summary>
public class TicketAttendeeDistributionSourceTests
{
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Maps_the_event_s_required_fields_to_the_three_chartable_metrics_only()
    {
        // Gender, DateOfBirth and Nationality chart. FirstName, Surname and IdNumber do not -
        // the identity number in particular must never reach the aggregator (ADR-0019 §5).
        await using var context = Arrange(
            requiredFields: [AttendeeField.FirstName, AttendeeField.Surname, AttendeeField.Gender,
                AttendeeField.DateOfBirth, AttendeeField.Nationality, AttendeeField.IdNumber]);
        var source = new TicketAttendeeDistributionSource(context);

        var result = await source.GetAsync(EventId, CancellationToken.None);

        Assert.Equal(3, result.CollectedMetrics.Count);
        Assert.Contains(CollectedAttendeeMetric.Gender, result.CollectedMetrics);
        Assert.Contains(CollectedAttendeeMetric.Age, result.CollectedMetrics);
        Assert.Contains(CollectedAttendeeMetric.Nationality, result.CollectedMetrics);
    }

    [Fact]
    public async Task An_event_that_asked_for_nothing_chartable_reports_no_metrics()
    {
        await using var context = Arrange(requiredFields: [AttendeeField.FirstName, AttendeeField.Surname]);
        var source = new TicketAttendeeDistributionSource(context);

        var result = await source.GetAsync(EventId, CancellationToken.None);

        Assert.Empty(result.CollectedMetrics);
    }

    [Fact]
    public async Task Attendee_snapshot_strings_match_the_aggregator_s_own_vocabulary_exactly()
    {
        // The aggregator string-matches these against its own constants
        // (AttendeeDistributionAggregator.NationalityDeutschland etc.) - a spelling mismatch
        // here silently mis-charts every attendee of that nationality as "Other" instead of
        // failing loudly, which is exactly why this is pinned character for character.
        await using var context = Arrange(
            requiredFields: [AttendeeField.Gender, AttendeeField.Nationality],
            tickets:
            [
                (Gender.Female, new DateOnly(1990, 1, 1), Nationality.Deutschland, TicketStatus.Active),
                (Gender.PreferNotToSay, null, Nationality.Turkiye, TicketStatus.Active)
            ]);
        var source = new TicketAttendeeDistributionSource(context);

        var result = await source.GetAsync(EventId, CancellationToken.None);

        Assert.Contains(result.Attendees, a => a.Gender == "Female" && a.Nationality == "Deutschland");
        Assert.Contains(result.Attendees, a => a.Gender == "PreferNotToSay" && a.Nationality == "Turkiye");
    }

    [Fact]
    public async Task Cancelled_tickets_are_excluded()
    {
        await using var context = Arrange(
            requiredFields: [AttendeeField.Gender],
            tickets:
            [
                (Gender.Male, null, null, TicketStatus.Active),
                (Gender.Female, null, null, TicketStatus.Cancelled)
            ]);
        var source = new TicketAttendeeDistributionSource(context);

        var result = await source.GetAsync(EventId, CancellationToken.None);

        var attendee = Assert.Single(result.Attendees);
        Assert.Equal("Male", attendee.Gender);
    }

    [Fact]
    public async Task A_ticket_with_nothing_snapshotted_reports_null_fields_rather_than_being_skipped()
    {
        // An old registration or a promoted waitlist entry - still occupies a seat, still
        // counted, just with nothing to chart.
        await using var context = Arrange(
            requiredFields: [AttendeeField.Gender],
            tickets: [(null, null, null, TicketStatus.Active)]);
        var source = new TicketAttendeeDistributionSource(context);

        var result = await source.GetAsync(EventId, CancellationToken.None);

        var attendee = Assert.Single(result.Attendees);
        Assert.Null(attendee.Gender);
        Assert.Null(attendee.DateOfBirth);
        Assert.Null(attendee.Nationality);
    }

    private static ApplicationDbContext Arrange(
        IReadOnlyList<AttendeeField> requiredFields,
        IReadOnlyList<(Gender? Gender, DateOnly? DateOfBirth, Nationality? Nationality, TicketStatus Status)>? tickets = null)
    {
        var context = TestDatabase.Create();

        context.EventRequiredFields.AddRange(
            requiredFields.Select(field => new EventRequiredField { EventId = EventId, Field = field }));

        var i = 0;
        foreach (var (gender, dateOfBirth, nationality, status) in tickets ?? [])
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = Guid.CreateVersion7(),
                TicketNumber = $"EVT-2026-{i:D6}",
                QrToken = $"token-{i}",
                Status = status,
                AttendeeGender = gender,
                AttendeeDateOfBirth = dateOfBirth,
                AttendeeNationality = nationality,
                CreatedDate = FakeClock.DefaultNow
            });
            i++;
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
