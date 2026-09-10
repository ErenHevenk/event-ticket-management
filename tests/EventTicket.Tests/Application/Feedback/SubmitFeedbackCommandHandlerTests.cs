using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Feedback.Commands.SubmitFeedback;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;
using FeedbackEntity = EventTicket.Domain.Entities.Feedback;

namespace EventTicket.Tests.Application.Feedback;

/// <summary>
/// The four ways a review can be refused, and the one way it goes through.
///
/// Each rejection test is written so that a single condition differs from the accepted
/// case, which is what makes it clear that the condition is the reason for the refusal
/// rather than something incidental to the setup.
/// </summary>
public class SubmitFeedbackCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Stores_the_review_when_the_event_is_completed_and_the_ticket_was_held()
    {
        await using var context = Arrange(EventStatus.Completed, TicketStatus.CheckedIn);
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            new SubmitFeedbackCommand(EventId, 5, "  Genuinely useful sessions.  "),
            CancellationToken.None);

        Assert.Equal(5, result.Rating);
        Assert.Equal(ParticipantId, result.UserId);
        // Stored trimmed, so a stray space does not become part of the comment.
        Assert.Equal("Genuinely useful sessions.", result.Comment);
        Assert.Equal(FakeClock.DefaultNow, result.CreatedDate);

        var stored = Assert.Single(context.Feedbacks);
        Assert.Equal(result.Id, stored.Id);
    }

    [Fact]
    public async Task An_active_ticket_is_enough_even_without_a_check_in()
    {
        // Somebody who registered but never made it through the door still attended in the
        // sense the rule cares about: they held a seat.
        await using var context = Arrange(EventStatus.Completed, TicketStatus.Active);
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            new SubmitFeedbackCommand(EventId, 4, null), CancellationToken.None);

        Assert.Equal(4, result.Rating);
        Assert.Null(result.Comment);
    }

    [Fact]
    public async Task A_blank_comment_is_stored_as_no_comment_at_all()
    {
        await using var context = Arrange(EventStatus.Completed, TicketStatus.CheckedIn);
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            new SubmitFeedbackCommand(EventId, 3, "   "), CancellationToken.None);

        Assert.Null(result.Comment);
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Refuses_a_review_before_the_event_is_completed(EventStatus status)
    {
        await using var context = Arrange(status, TicketStatus.CheckedIn);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new SubmitFeedbackCommand(EventId, 5, "Too early."), CancellationToken.None));

        Assert.Empty(context.Feedbacks);
    }

    [Fact]
    public async Task Refuses_a_review_from_somebody_who_never_registered()
    {
        await using var context = Arrange(EventStatus.Completed, ticketStatus: null);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new SubmitFeedbackCommand(EventId, 5, "I heard it was good."), CancellationToken.None));

        Assert.Empty(context.Feedbacks);
    }

    [Fact]
    public async Task Refuses_a_review_from_somebody_who_gave_their_ticket_back()
    {
        await using var context = Arrange(EventStatus.Completed, TicketStatus.Cancelled);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new SubmitFeedbackCommand(EventId, 1, "Did not go."), CancellationToken.None));

        Assert.Empty(context.Feedbacks);
    }

    [Fact]
    public async Task Refuses_a_second_review_of_the_same_event()
    {
        await using var context = Arrange(EventStatus.Completed, TicketStatus.CheckedIn);
        var handler = HandlerFor(context);

        await handler.Handle(
            new SubmitFeedbackCommand(EventId, 5, "First impression."), CancellationToken.None);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new SubmitFeedbackCommand(EventId, 1, "Changed my mind."), CancellationToken.None));

        // The first review is untouched: a second attempt does not overwrite it.
        var stored = Assert.Single(context.Feedbacks);
        Assert.Equal(5, stored.Rating);
        Assert.Equal("First impression.", stored.Comment);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = Arrange(EventStatus.Completed, TicketStatus.CheckedIn);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new SubmitFeedbackCommand(Guid.CreateVersion7(), 5, null), CancellationToken.None));
    }

    [Fact]
    public async Task Ignores_a_user_id_the_caller_might_hope_to_influence()
    {
        // The command carries no user id at all, and the review is attributed to the token.
        // If that ever changes, this test is the one that should stop it.
        await using var context = Arrange(EventStatus.Completed, TicketStatus.CheckedIn);
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            new SubmitFeedbackCommand(EventId, 5, null), CancellationToken.None);

        Assert.Equal(ParticipantId, result.UserId);
        Assert.NotEqual(OrganizerId, result.UserId);
    }

    [Fact]
    public async Task Records_the_review_in_the_audit_trail()
    {
        await using var context = Arrange(EventStatus.Completed, TicketStatus.CheckedIn);
        var auditTrail = new AuditTrail();

        var result = await HandlerFor(context, auditTrail).Handle(
            new SubmitFeedbackCommand(EventId, 4, "Worth the afternoon."), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("FeedbackSubmitted", recorded.Action);
        // "Feedback", not "FeedbackEntity" - nameof on the using alias at the top of the
        // handler would have written the alias into the trail.
        Assert.Equal("Feedback", recorded.EntityName);
        Assert.Equal(result.Id, recorded.EntityId);
    }

    [Fact]
    public async Task Records_nothing_when_the_review_is_refused()
    {
        // The guards throw before the row is written, so there is nothing to describe. The
        // behavior would discard it anyway, but a trail that names reviews which do not exist
        // is worse than no trail.
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context, auditTrail).Handle(
            new SubmitFeedbackCommand(EventId, 5, null), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    // -----------------------------------------------------------------------------------

    private static SubmitFeedbackCommandHandler HandlerFor(
        ApplicationDbContext context,
        AuditTrail? auditTrail = null) =>
        new(context,
            new FakeCurrentUser(ParticipantId, UserRole.Participant),
            new FakeClock(),
            auditTrail ?? new AuditTrail());

    /// <summary>
    /// One organizer, one participant, one event and - unless the ticket status is null -
    /// one ticket. Only the two arguments differ between tests.
    /// </summary>
    private static ApplicationDbContext Arrange(EventStatus eventStatus, TicketStatus? ticketStatus)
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
                CreatedDate = now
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
            Status = eventStatus,
            StartDate = now.AddDays(-2),
            EndDate = now.AddDays(-2).AddHours(4),
            RegistrationStartDate = now.AddDays(-30),
            RegistrationEndDate = now.AddDays(-3),
            CreatedDate = now.AddDays(-40)
        });

        if (ticketStatus is { } status)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = ParticipantId,
                TicketNumber = "EVT-2026-000001",
                QrToken = "qr-token-000001",
                Status = status,
                CreatedDate = now.AddDays(-20)
            });
        }

        context.SaveChanges();

        // Nothing tracked from the arrange step, so the handler reads the way it would in a
        // fresh request rather than from a warm change tracker.
        context.ChangeTracker.Clear();

        return context;
    }
}
