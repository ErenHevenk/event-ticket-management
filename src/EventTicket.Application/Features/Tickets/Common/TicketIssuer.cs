using System.Security.Cryptography;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// Draws a unique ticket number and QR token and stages a new <see cref="Ticket"/>. Used by
/// registration and by the waitlist promotion that cancellation triggers, so the two cannot
/// drift apart on how a ticket number is drawn or retried.
///
/// Takes no <c>SaveChangesAsync</c> of its own - both callers control their own save and
/// row-lock commit sequencing.
/// </summary>
internal static class TicketIssuer
{
    private const int MaxTicketNumberAttempts = 5;

    public static async Task<Ticket> IssueAsync(
        IApplicationDbContext context,
        ITicketNumberGenerator ticketNumberGenerator,
        Guid eventId,
        Guid userId,
        DateTimeOffset issuedAt,
        CancellationToken cancellationToken)
    {
        var ticket = new Ticket
        {
            EventId = eventId,
            UserId = userId,
            TicketNumber = await GenerateUniqueTicketNumberAsync(
                context, ticketNumberGenerator, issuedAt, cancellationToken),
            QrToken = GenerateQrToken(),
            CreatedDate = issuedAt
        };

        context.Tickets.Add(ticket);
        return ticket;
    }

    /// <summary>
    /// The generator draws from a 1,000,000-number space per year, which collides often enough
    /// over a real year of traffic to be worth checking rather than trusting: at 1,000 tickets
    /// issued in one year, birthday-paradox odds put a collision at roughly 39%. Checked here
    /// so a collision costs a retry instead of surfacing as a 409 that blames the recipient
    /// for someone else's number. The unique index is still the actual guarantee - see
    /// ADR-0011 - this only keeps that guarantee from ever being the caller's problem.
    /// </summary>
    private static async Task<string> GenerateUniqueTicketNumberAsync(
        IApplicationDbContext context,
        ITicketNumberGenerator ticketNumberGenerator,
        DateTimeOffset issuedAt,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxTicketNumberAttempts; attempt++)
        {
            var candidate = ticketNumberGenerator.Generate(issuedAt);

            var taken = await context.Tickets
                .AnyAsync(ticket => ticket.TicketNumber == candidate, cancellationToken);

            if (!taken)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"Could not generate a unique ticket number after {MaxTicketNumberAttempts} attempts.");
    }

    /// <summary>
    /// The opaque secret the QR image encodes: 256 bits from a CSPRNG, never derived from the
    /// ticket number, so reading one tells you nothing about the other.
    /// </summary>
    private static string GenerateQrToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
