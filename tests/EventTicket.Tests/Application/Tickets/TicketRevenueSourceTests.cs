using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// The real implementation behind Intern 4's revenue dashboard and organizer reports (#109),
/// replacing <c>EmptyTicketRevenueSource</c> now that <c>Ticket.PricePaid</c> exists (#108,
/// ADR-0307).
/// </summary>
public class TicketRevenueSourceTests
{
    private static readonly Guid EventId = Guid.CreateVersion7();
    private static readonly Guid OtherEventId = Guid.CreateVersion7();

    [Fact]
    public async Task Sums_price_paid_across_active_and_checked_in_tickets()
    {
        await using var context = Arrange(
        [
            (EventId, 100.00m, TicketStatus.Active),
            (EventId, 250.50m, TicketStatus.CheckedIn),
        ]);
        var source = new TicketRevenueSource(context);

        var gross = await source.SumPaidForEventAsync(EventId, CancellationToken.None);

        Assert.Equal(350.50m, gross);
    }

    [Fact]
    public async Task A_cancelled_ticket_is_not_revenue()
    {
        // The feature has no refunds - a cancelled paid ticket gave the seat back and must
        // not keep inflating the total (ADR-0020 §1).
        await using var context = Arrange(
        [
            (EventId, 100.00m, TicketStatus.Active),
            (EventId, 100.00m, TicketStatus.Cancelled),
        ]);
        var source = new TicketRevenueSource(context);

        var gross = await source.SumPaidForEventAsync(EventId, CancellationToken.None);

        Assert.Equal(100.00m, gross);
    }

    [Fact]
    public async Task A_free_event_with_no_tickets_reports_zero_not_an_error()
    {
        await using var context = Arrange([]);
        var source = new TicketRevenueSource(context);

        var gross = await source.SumPaidForEventAsync(EventId, CancellationToken.None);

        Assert.Equal(0.00m, gross);
    }

    [Fact]
    public async Task The_batch_reader_only_sums_each_event_s_own_tickets()
    {
        await using var context = Arrange(
        [
            (EventId, 100.00m, TicketStatus.Active),
            (OtherEventId, 40.00m, TicketStatus.Active),
            (OtherEventId, 60.00m, TicketStatus.CheckedIn),
        ]);
        var source = new TicketRevenueSource(context);

        var paid = await source.SumPaidForEventsAsync([EventId, OtherEventId], CancellationToken.None);

        Assert.Equal(100.00m, paid[EventId]);
        Assert.Equal(100.00m, paid[OtherEventId]);
    }

    [Fact]
    public async Task The_batch_reader_omits_an_event_with_nothing_to_sum_rather_than_a_zero_entry()
    {
        // GetOrganizerReportQueryHandler reads this back with TryGetValue, so a missing key
        // and a key mapped to 0 mean the same thing to that caller.
        await using var context = Arrange([(OtherEventId, 100.00m, TicketStatus.Active)]);
        var source = new TicketRevenueSource(context);

        var paid = await source.SumPaidForEventsAsync([EventId, OtherEventId], CancellationToken.None);

        Assert.False(paid.ContainsKey(EventId));
    }

    private static ApplicationDbContext Arrange(
        IReadOnlyList<(Guid EventId, decimal PricePaid, TicketStatus Status)> tickets)
    {
        var context = TestDatabase.Create();

        var i = 0;
        foreach (var (eventId, pricePaid, status) in tickets)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = eventId,
                UserId = Guid.CreateVersion7(),
                TicketNumber = $"EVT-2026-{i:D6}",
                QrToken = $"token-{i}",
                Status = status,
                PricePaid = pricePaid,
                CreatedDate = FakeClock.DefaultNow,
            });
            i++;
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
