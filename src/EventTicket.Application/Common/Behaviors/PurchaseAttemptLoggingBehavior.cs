using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Cart.Commands.AddToCart;
using EventTicket.Application.Features.Tickets.Commands.Checkout;
using EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;
using EventTicket.Application.Features.Waitlist.Commands.JoinWaitlist;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicket.Application.Common.Behaviors;

/// <summary>
/// A queryable line for every attempt at the four doors a ticket or a cart line can come
/// through - who, which event(s), how many, and whether it worked - so a pattern of repeated
/// refusals from one account or against one event is something a reader can actually find,
/// rather than living only in a per-ticket <see cref="IAuditTrail"/> row that success-only
/// logging never writes and <c>GlobalExceptionHandler</c>'s generic
/// <c>{Status} on {Method} {Path}</c> line never names.
///
/// <para>
/// Registered pipeline-wide, the same way <see cref="AuditLoggingBehavior{TRequest,TResponse}"/>
/// is, rather than touching <c>CheckoutCommandHandler</c>, <c>RegisterForEventCommandHandler</c>,
/// <c>AddToCartCommandHandler</c> or <c>JoinWaitlistCommandHandler</c> directly - those four are
/// this codebase's most carefully ordered files, and pattern-matching on the request type here
/// gets the same result with no edits to any of them.
/// </para>
///
/// <para>
/// <b>Never logs attendee details.</b> Only an event id, a caller id and a count ever reach a
/// log line - no name, date of birth, nationality or identity number, matching the discipline
/// <c>AuditLoggingBehavior</c> and the identity-masking at the DTO boundary already hold to.
/// </para>
/// </summary>
public sealed class PurchaseAttemptLoggingBehavior<TRequest, TResponse>(
    ICurrentUser currentUser,
    ILogger<PurchaseAttemptLoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var summary = Summarize(request);
        if (summary is null)
        {
            return await next();
        }

        try
        {
            var response = await next();

            logger.LogInformation(
                "Purchase attempt succeeded: {Request} by {UserId} for event(s) {EventIds}, count {Count}.",
                typeof(TRequest).Name, currentUser.UserId, summary.EventIds, summary.Count);

            return response;
        }
        catch (Exception ex) when (ex is ConflictException or NotFoundException)
        {
            // The frequent, expected refusals - a full event, a closed window, a tampered
            // quantity. Worth a line precisely because these are what a repeated pattern from
            // one account or against one event looks like; anything else is left to
            // GlobalExceptionHandler's own LogError, so an unexpected failure is not logged
            // twice under two different messages.
            var errorCode = (ex as ConflictException)?.ErrorCode;

            logger.LogInformation(
                "Purchase attempt refused: {Request} by {UserId} for event(s) {EventIds}, count {Count} - {ExceptionType} {ErrorCode}.",
                typeof(TRequest).Name, currentUser.UserId, summary.EventIds, summary.Count,
                ex.GetType().Name, errorCode);

            throw;
        }
    }

    private static PurchaseAttemptSummary? Summarize(TRequest request) => request switch
    {
        CheckoutCommand checkout => new PurchaseAttemptSummary(
            [.. checkout.Lines.Select(line => line.EventId)],
            checkout.Lines.Sum(line => line.Attendees.Count)),

        RegisterForEventCommand register => new PurchaseAttemptSummary(
            [register.EventId], register.Attendees.Count),

        AddToCartCommand addToCart => new PurchaseAttemptSummary(
            [addToCart.EventId], addToCart.Quantity),

        JoinWaitlistCommand joinWaitlist => new PurchaseAttemptSummary([joinWaitlist.EventId], 1),

        _ => null,
    };

    private sealed record PurchaseAttemptSummary(IReadOnlyList<Guid> EventIds, int Count);
}
