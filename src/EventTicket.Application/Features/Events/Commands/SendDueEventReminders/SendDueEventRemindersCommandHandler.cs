using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Persistence;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicket.Application.Features.Events.Commands.SendDueEventReminders;

public sealed class SendDueEventRemindersCommandHandler(
    IApplicationDbContext context,
    IDateTimeProvider clock,
    IEmailSender emailSender,
    IAppUrlProvider appUrls,
    ILogger<SendDueEventRemindersCommandHandler> logger)
    : IRequestHandler<SendDueEventRemindersCommand, int>
{
    public async Task<int> Handle(SendDueEventRemindersCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var horizon = now + request.LeadTime;

        // The query only narrows; EventReminderRules.IsDue decides, after materialising. Plain
        // comparisons translate the same way in every provider, and the rule stays in one place
        // that a test can pin without a database (docs/TESTING.md, "will lie to you about LINQ").
        var events = (await context.Events
                .AsNoTracking()
                .Where(e => (e.Status == EventStatus.Published || e.Status == EventStatus.RegistrationClosed)
                    && e.StartDate > now
                    && e.StartDate <= horizon)
                .Select(e => new DueEvent(
                    e.Id,
                    e.Title,
                    e.Status,
                    e.StartDate,
                    e.Venue!.Name,
                    e.Venue.Address))
                .ToListAsync(cancellationToken))
            .Where(e => EventReminderRules.IsDue(e.Status, e.StartDate, now, request.LeadTime))
            .OrderBy(e => e.StartDate)
            .ToList();

        if (events.Count == 0)
        {
            return 0;
        }

        var eventIds = events.Select(e => e.Id).ToList();

        // Every seat still held - CheckedIn counts as held everywhere else too, and a party of
        // friends is several tickets on one account, which is still one email.
        var held = await context.Tickets
            .AsNoTracking()
            .Where(ticket => eventIds.Contains(ticket.EventId) && ticket.Status != TicketStatus.Cancelled)
            .Select(ticket => new HeldTicket(ticket.EventId, ticket.UserId, ticket.Id, ticket.TicketNumber))
            .ToListAsync(cancellationToken);

        var alreadySent = (await context.EventReminders
                .AsNoTracking()
                .Where(reminder => eventIds.Contains(reminder.EventId))
                .Select(reminder => new { reminder.EventId, reminder.UserId, reminder.EventStartDate })
                .ToListAsync(cancellationToken))
            .Select(reminder => (reminder.EventId, reminder.UserId, reminder.EventStartDate.UtcDateTime))
            .ToHashSet();

        var userIds = held.Select(ticket => ticket.UserId).Distinct().ToList();

        var recipients = await context.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Name, user.Email })
            .ToDictionaryAsync(user => user.Id, cancellationToken);

        var claimed = 0;

        foreach (var @event in events)
        {
            var holders = held
                .Where(ticket => ticket.EventId == @event.Id)
                .GroupBy(ticket => ticket.UserId)
                .OrderBy(holder => holder.Key);

            foreach (var holder in holders)
            {
                // Keyed on the start as well: a reminder for the date the event used to have
                // says nothing about the date it has now.
                if (alreadySent.Contains((@event.Id, holder.Key, @event.StartDate.UtcDateTime))
                    || !recipients.TryGetValue(holder.Key, out var recipient))
                {
                    continue;
                }

                if (!await TryClaimAsync(@event, holder.Key, now, cancellationToken))
                {
                    continue;
                }

                claimed++;

                await SendAsync(
                    @event,
                    holder.Key,
                    recipient.Email,
                    recipient.Name,
                    [.. holder.OrderBy(ticket => ticket.TicketNumber).Select(ticket => (ticket.TicketId, ticket.TicketNumber))],
                    cancellationToken);
            }
        }

        return claimed;
    }

    /// <summary>
    /// Writes and commits the reminder row before anything is sent - at most once, not at least
    /// once (ADR-0213). A process that dies between the commit and the send loses that one
    /// reminder; the alternative order would send it again on every restart until the row
    /// finally landed, which is the worse failure for an email somebody did not ask for.
    ///
    /// One row per commit rather than one batch, so a unique-index refusal - another instance
    /// claimed this reminder first - costs only this reminder, not every one after it.
    /// </summary>
    private async Task<bool> TryClaimAsync(
        DueEvent @event,
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var reminder = new EventReminder
        {
            EventId = @event.Id,
            UserId = userId,
            EventStartDate = @event.StartDate,
            SentDate = now
        };

        context.EventReminders.Add(reminder);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (UniqueConstraintViolation.IsCausedBy(exception))
        {
            // ux_event_reminders_event_user_start: somebody else sent it. Not an error.
            context.EventReminders.Entry(reminder).State = EntityState.Detached;
            logger.LogDebug(
                "The reminder for event {EventId} to user {UserId} was already claimed elsewhere.",
                @event.Id,
                userId);

            return false;
        }
    }

    private async Task SendAsync(
        DueEvent @event,
        Guid userId,
        string email,
        string name,
        IReadOnlyList<(Guid TicketId, string TicketNumber)> tickets,
        CancellationToken cancellationToken)
    {
        try
        {
            await emailSender.SendAsync(
                EventReminderEmail.Build(
                    email,
                    name,
                    @event.Title,
                    @event.StartDate,
                    @event.VenueName,
                    @event.VenueAddress,
                    tickets,
                    appUrls),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The same line ApproveEventCommandHandler draws: a notification failing cannot
            // undo committed work, and one dead transport must not stop every other ticket
            // holder from hearing about their event.
            logger.LogWarning(
                exception,
                "Could not send the reminder for event {EventId} to user {UserId}; it will not be retried.",
                @event.Id,
                userId);
        }
    }

    private sealed record DueEvent(
        Guid Id,
        string Title,
        EventStatus Status,
        DateTimeOffset StartDate,
        string VenueName,
        string VenueAddress);

    private sealed record HeldTicket(Guid EventId, Guid UserId, Guid TicketId, string TicketNumber);
}
