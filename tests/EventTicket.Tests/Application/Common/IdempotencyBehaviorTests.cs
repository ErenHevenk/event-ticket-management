using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Idempotency;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Application.Features.Tickets.Queries.GetTicketDetails;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using MediatR;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Common;

/// <summary>
/// The behavior in isolation, apart from any one handler - a stand-in <see cref="FakeRequest"/>
/// plays the part <c>CheckoutCommand</c>/<c>RegisterForEventCommand</c> play in the real
/// pipeline, and both answer with <see cref="TicketDetailsDto"/> lists, the one response shape
/// this behavior knows how to identify and rebuild for a replay. See ADR-0313.
/// </summary>
public class IdempotencyBehaviorTests
{
    private sealed record FakeRequest(string Body, string? IdempotencyKey = null) : IIdempotentRequest;

    [Fact]
    public async Task No_key_calls_the_handler_and_persists_nothing()
    {
        await using var context = TestDatabase.Create();
        var behavior = BehaviorFor(context, Guid.CreateVersion7(), out _);
        var calls = 0;
        Task<IReadOnlyList<TicketDetailsDto>> Next(CancellationToken _ = default)
        {
            calls++;
            return Task.FromResult<IReadOnlyList<TicketDetailsDto>>([Ticket()]);
        }

        var response = await behavior.Handle(new FakeRequest("body"), Next, CancellationToken.None);

        Assert.Single(response);
        Assert.Equal(1, calls);
        Assert.Empty(context.IdempotencyKeys);
    }

    [Fact]
    public async Task A_new_key_claims_and_persists_only_the_ticket_ids()
    {
        await using var context = TestDatabase.Create();
        var userId = Guid.CreateVersion7();
        var behavior = BehaviorFor(context, userId, out _);
        var ticket = Ticket();
        var calls = 0;
        Task<IReadOnlyList<TicketDetailsDto>> Next(CancellationToken _ = default)
        {
            calls++;
            return Task.FromResult<IReadOnlyList<TicketDetailsDto>>([ticket]);
        }

        var response = await behavior.Handle(new FakeRequest("body", "key-1"), Next, CancellationToken.None);

        Assert.Same(ticket, Assert.Single(response));
        Assert.Equal(1, calls);
        var stored = Assert.Single(context.IdempotencyKeys);
        Assert.Equal(userId, stored.UserId);
        Assert.Equal(nameof(FakeRequest), stored.RequestName);
        Assert.Equal("key-1", stored.Key);
        Assert.NotNull(stored.CompletedAt);
        // Only the id travels into storage - never the name, the QR image or anything else
        // this fixture's ticket carries, which is the whole point of the redesign.
        Assert.Contains(ticket.Id.ToString(), stored.TicketIds);
        Assert.DoesNotContain(ticket.AttendeeName, stored.TicketIds);
        Assert.DoesNotContain(ticket.QrCodeImage, stored.TicketIds);
    }

    [Fact]
    public async Task A_repeated_key_with_the_same_body_replays_by_re_reading_the_ticket_live()
    {
        await using var context = TestDatabase.Create();
        var ticketId = Guid.CreateVersion7();
        var firstAnswer = Ticket(ticketId, ticketNumber: "EVT-FIRST-0001");
        // What the second call's live re-read answers with - deliberately a different object
        // (a different ticket number) than the one the handler first returned, so a passing
        // test proves the replay actually went through the sender rather than the original
        // in-memory value surviving by accident.
        var reReadAnswer = Ticket(ticketId, ticketNumber: "EVT-REREAD-0001");
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Is<GetTicketDetailsQuery>(q => q.TicketId == ticketId), Arg.Any<CancellationToken>())
            .Returns(reReadAnswer);

        var behavior = BehaviorFor(context, Guid.CreateVersion7(), out _, sender);
        var calls = 0;
        Task<IReadOnlyList<TicketDetailsDto>> Next(CancellationToken _ = default)
        {
            calls++;
            return Task.FromResult<IReadOnlyList<TicketDetailsDto>>([firstAnswer]);
        }

        var first = await behavior.Handle(new FakeRequest("body", "key-1"), Next, CancellationToken.None);
        var second = await behavior.Handle(new FakeRequest("body", "key-1"), Next, CancellationToken.None);

        Assert.Equal("EVT-FIRST-0001", Assert.Single(first).TicketNumber);
        Assert.Equal("EVT-REREAD-0001", Assert.Single(second).TicketNumber);
        Assert.Equal(1, calls);
        await sender.Received(1).Send(Arg.Is<GetTicketDetailsQuery>(q => q.TicketId == ticketId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_repeated_key_with_a_different_body_is_refused_not_replayed()
    {
        await using var context = TestDatabase.Create();
        var behavior = BehaviorFor(context, Guid.CreateVersion7(), out _);
        var calls = 0;
        Task<IReadOnlyList<TicketDetailsDto>> Next(CancellationToken _ = default)
        {
            calls++;
            return Task.FromResult<IReadOnlyList<TicketDetailsDto>>([Ticket()]);
        }

        await behavior.Handle(new FakeRequest("body-one", "key-1"), Next, CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            behavior.Handle(new FakeRequest("body-two", "key-1"), Next, CancellationToken.None));

        Assert.Equal(IdempotencyErrorCodes.Reused, ex.ErrorCode);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task A_key_still_in_flight_is_refused_not_replayed()
    {
        await using var context = TestDatabase.Create();
        var userId = Guid.CreateVersion7();
        var behavior = BehaviorFor(context, userId, out _);

        // Stands in for a concurrent request that claimed the key and has not finished yet -
        // CompletedAt null is what makes this "in flight" rather than "done".
        context.IdempotencyKeys.Add(new IdempotencyKey
        {
            UserId = userId,
            RequestName = nameof(FakeRequest),
            Key = "key-1",
            RequestHash = "irrelevant-for-this-check",
            CompletedAt = null,
            CreatedDate = FakeClock.DefaultNow,
        });
        await context.SaveChangesAsync();

        var calls = 0;
        Task<IReadOnlyList<TicketDetailsDto>> Next(CancellationToken _ = default)
        {
            calls++;
            return Task.FromResult<IReadOnlyList<TicketDetailsDto>>([Ticket()]);
        }

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            behavior.Handle(new FakeRequest("body", "key-1"), Next, CancellationToken.None));

        Assert.Equal(IdempotencyErrorCodes.InFlight, ex.ErrorCode);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task A_failed_attempt_frees_the_key_so_a_retry_can_still_succeed()
    {
        await using var context = TestDatabase.Create();
        var behavior = BehaviorFor(context, Guid.CreateVersion7(), out _);
        var calls = 0;
        Task<IReadOnlyList<TicketDetailsDto>> FailingNext(CancellationToken _ = default)
        {
            calls++;
            throw new InvalidOperationException("boom");
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            behavior.Handle(new FakeRequest("body", "key-1"), FailingNext, CancellationToken.None));

        Assert.Equal(1, calls);
        // The claim from the failed attempt must not survive it - otherwise every retry after
        // a genuine failure would be refused as "in flight" forever.
        Assert.Empty(context.IdempotencyKeys);

        Task<IReadOnlyList<TicketDetailsDto>> SucceedingNext(CancellationToken _ = default)
        {
            calls++;
            return Task.FromResult<IReadOnlyList<TicketDetailsDto>>([Ticket()]);
        }

        var response = await behavior.Handle(new FakeRequest("body", "key-1"), SucceedingNext, CancellationToken.None);

        Assert.Single(response);
        Assert.Equal(2, calls);
    }

    private static TicketDetailsDto Ticket(Guid? id = null, string ticketNumber = "EVT-2026-000001") =>
        new(
            id ?? Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Angular and .NET Meetup",
            FakeClock.DefaultNow,
            "Software",
            "software",
            "https://cdn.example.com/cover.jpg",
            "Main Auditorium",
            "1 Main Street",
            "Istanbul",
            ticketNumber,
            "Pat Participant",
            null,
            null,
            null,
            null,
            "data:image/png;base64,",
            TicketStatus.Active,
            FakeClock.DefaultNow,
            10m,
            null);

    private static IdempotencyBehavior<FakeRequest, IReadOnlyList<TicketDetailsDto>> BehaviorFor(
        ApplicationDbContext context, Guid userId, out FakeClock clock, ISender? sender = null)
    {
        clock = new FakeClock();
        return new(
            context,
            new FakeCurrentUser(userId, UserRole.Participant),
            clock,
            sender ?? Substitute.For<ISender>());
    }
}
