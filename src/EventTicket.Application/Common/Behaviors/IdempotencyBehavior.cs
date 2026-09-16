using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Idempotency;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Application.Features.Tickets.Queries.GetTicketDetails;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Common.Behaviors;

/// <summary>
/// Makes a request replay-safe when the caller sends an <c>Idempotency-Key</c> header - a
/// resubmitted checkout or registration answers with the first attempt's own result instead of
/// buying a second seat. See ADR-0313.
///
/// <para>
/// A request that does not implement <see cref="IIdempotentRequest"/>, or sends no key, is
/// untouched - this behavior calls <c>next()</c> and returns exactly what it returns, same as
/// if it were not registered at all. Every existing caller keeps working unchanged.
/// </para>
///
/// <para>
/// Registered between <c>ValidationBehavior</c> and <c>AuditLoggingBehavior</c>
/// (<c>DependencyInjection.AddApplication</c>) on purpose: a request that fails validation
/// never claims a key, and a replayed response is returned before <c>AuditLoggingBehavior</c>
/// or the handler ever run, so nothing is recorded twice for one purchase.
/// </para>
///
/// <para>
/// <b>A replay is rebuilt from the ticket ids the first attempt issued, not stored whole.</b>
/// The claimed row keeps only those ids; a replay re-reads each ticket live through
/// <see cref="GetTicketDetailsQuery"/>, the same query <c>GET /api/tickets/{id}</c> uses.
/// Two things that follow from that: the row never holds a second copy of attendee details or
/// a QR image nothing ever expires (ADR-0019 §5), and a replay reflects the ticket's current
/// state - cancelled since the first attempt, say - rather than repeating a stale "Active".
/// Only requests answering with <c>IReadOnlyList&lt;TicketDetailsDto&gt;</c> can use this
/// behavior today for exactly that reason; see <see cref="IdentifyForReplay"/>.
/// </para>
/// </summary>
public sealed class IdempotencyBehavior<TRequest, TResponse>(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    ISender sender)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IIdempotentRequest idempotent
            || string.IsNullOrWhiteSpace(idempotent.IdempotencyKey))
        {
            return await next();
        }

        var userId = currentUser.RequireUserId();
        var requestName = typeof(TRequest).Name;
        var key = idempotent.IdempotencyKey;
        var requestHash = Hash(request);

        var existing = await context.IdempotencyKeys.SingleOrDefaultAsync(
            row => row.UserId == userId && row.RequestName == requestName && row.Key == key,
            cancellationToken);

        if (existing is not null)
        {
            if (existing.CompletedAt is null)
            {
                // Somebody else's attempt with this same key is still in flight - not "already
                // done", so there is nothing yet to replay.
                throw new ConflictException(
                    "This request is already being processed. Please wait a moment before retrying.",
                    IdempotencyErrorCodes.InFlight);
            }

            if (existing.RequestHash != requestHash)
            {
                throw new ConflictException(
                    "This idempotency key was already used for a different request.",
                    IdempotencyErrorCodes.Reused);
            }

            return await ReplayAsync(existing.TicketIds!, cancellationToken);
        }

        var claim = new IdempotencyKey
        {
            UserId = userId,
            RequestName = requestName,
            Key = key,
            RequestHash = requestHash,
            CreatedDate = clock.UtcNow,
        };

        context.IdempotencyKeys.Add(claim);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (IdempotencyPersistenceConflicts.MapDuplicateClaimRace(ex) is { } conflict)
        {
            // Lost the race to claim this key - another request (this caller's own retry,
            // fired before the first got far enough to be found by the read above) claimed it
            // first.
            throw conflict;
        }

        TResponse response;

        try
        {
            response = await next();
        }
        catch
        {
            // Not context.IdempotencyKeys.Remove(claim) followed by SaveChangesAsync - the
            // handler that just threw may have left other entities staged on this same tracked
            // context (mid-way through TicketRegistrar, say, before its own rollback), and a
            // second SaveChangesAsync through the tracker would try to flush those too. Raw SQL
            // frees exactly this one row and nothing else.
            await context.DeleteIdempotencyKeyAsync(claim.Id, cancellationToken);
            throw;
        }

        claim.CompletedAt = clock.UtcNow;
        claim.TicketIds = JsonSerializer.Serialize(IdentifyForReplay(response));
        await context.SaveChangesAsync(cancellationToken);

        return response;
    }

    /// <summary>
    /// The ticket ids a completed response is made of, in the same order the response listed
    /// them - <see cref="ReplayAsync"/> rebuilds a replay in this same order. Both requests
    /// wired to this behavior today (<c>CheckoutCommand</c>, <c>RegisterForEventCommand</c>)
    /// answer with exactly this shape. A third one with a different response would need this
    /// behavior taught how to identify and rebuild it - deliberately not a silent fallback to
    /// storing the response wholesale again, which is the thing this design moved away from.
    /// </summary>
    private static IReadOnlyList<Guid> IdentifyForReplay(TResponse response) => response switch
    {
        IReadOnlyList<TicketDetailsDto> tickets => tickets.Select(ticket => ticket.Id).ToList(),
        _ => throw new InvalidOperationException(
            $"IdempotencyBehavior does not know how to identify a {typeof(TResponse).Name} " +
            "response for replay."),
    };

    private async Task<TResponse> ReplayAsync(string ticketIdsJson, CancellationToken cancellationToken)
    {
        var ticketIds = JsonSerializer.Deserialize<List<Guid>>(ticketIdsJson)!;
        var tickets = new List<TicketDetailsDto>(ticketIds.Count);

        foreach (var ticketId in ticketIds)
        {
            tickets.Add(await sender.Send(new GetTicketDetailsQuery(ticketId), cancellationToken));
        }

        return tickets is TResponse response
            ? response
            : throw new InvalidOperationException(
                $"Rebuilt a replay as a ticket list, which is not assignable to {typeof(TResponse).Name}.");
    }

    private static string Hash(TRequest request)
    {
        var json = JsonSerializer.Serialize(request);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexStringLower(bytes);
    }
}
