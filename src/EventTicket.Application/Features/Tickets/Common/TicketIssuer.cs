using System.Security.Cryptography;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// What one ticket is snapshotted with at the moment it is issued - never read from
/// <c>User</c> later (ADR-0306). All six are optional: an event's own required-field set
/// (#77) decides which of them registration actually asked for, and that is not known at
/// this layer.
///
/// <paramref name="ForSelf"/> is the caller saying "this attendee is me" (#155). It is the
/// only thing that lets the caller's own profile fill a deferred field the entry left blank -
/// see <see cref="SelfAttendee"/>. Off by default, so every existing caller and every sent
/// entry keeps #156's boundary: a friend's ticket is never filled from the caller's profile.
/// </summary>
public sealed record AttendeeDetails(
    string? FirstName,
    string? Surname,
    DateOnly? DateOfBirth,
    Gender? Gender,
    Nationality? Nationality,
    string? IdNumber,
    bool ForSelf = false);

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
        CancellationToken cancellationToken,
        AttendeeDetails? attendee = null,
        decimal pricePaid = 0m,
        Guid? purchaseId = null)
    {
        var ticket = new Ticket
        {
            EventId = eventId,
            UserId = userId,
            TicketNumber = await GenerateUniqueTicketNumberAsync(
                context, ticketNumberGenerator, issuedAt, cancellationToken),
            QrToken = GenerateQrToken(),
            CreatedDate = issuedAt,
            AttendeeFirstName = attendee?.FirstName,
            AttendeeSurname = attendee?.Surname,
            AttendeeDateOfBirth = attendee?.DateOfBirth,
            AttendeeGender = attendee?.Gender,
            AttendeeNationality = attendee?.Nationality,
            AttendeeIdNumber = attendee?.IdNumber,
            // Defaults to 0 rather than being required: the waitlist promotion in
            // CancelTicketCommandHandler is free registration's own continuation (ADR-0302),
            // not a second issuing path, so it passes the event's real price the same way
            // RegisterForEventCommandHandler does - the default only covers a caller that
            // genuinely means "free" (nothing does, today).
            PricePaid = pricePaid,
            PurchaseId = purchaseId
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

            // Registering several attendees in one request issues them in a loop under one
            // SaveChangesAsync (ADR-0306), so a sibling drawn earlier in the same loop is
            // staged here but not yet saved - AnyAsync alone cannot see it, and two attendees
            // in the same party could otherwise draw the same number and only find out when
            // the single batched insert fails. .Local is the in-memory check for exactly that.
            var taken = context.Tickets.Local.Any(ticket => ticket.TicketNumber == candidate)
                || await context.Tickets.AnyAsync(ticket => ticket.TicketNumber == candidate, cancellationToken);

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
