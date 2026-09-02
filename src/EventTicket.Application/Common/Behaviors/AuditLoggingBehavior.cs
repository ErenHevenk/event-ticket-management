using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicket.Application.Common.Behaviors;

/// <summary>
/// Persists whatever the handler recorded through <see cref="IAuditTrail"/>, once the
/// handler has returned without throwing. A validation failure or a refusal never reaches
/// here - <c>next()</c> throws first - so nothing is ever written for an operation that did
/// not actually happen. See ADR-0102.
///
/// Registered pipeline-wide, the same way <c>ValidationBehavior</c> is: this runs for every
/// request, but writes nothing for the ones nobody called <see cref="IAuditTrail.Record"/>
/// during - most of them. Cheap to leave switched on everywhere.
/// </summary>
public sealed class AuditLoggingBehavior<TRequest, TResponse>(
    IApplicationDbContext context,
    AuditTrail auditTrail,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    ILogger<AuditLoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next();

        if (auditTrail.Entries.Count == 0)
        {
            return response;
        }

        var now = clock.UtcNow;

        foreach (var entry in auditTrail.Entries)
        {
            context.AuditLogs.Add(new AuditLog
            {
                UserId = entry.ActorUserId ?? currentUser.UserId,
                Action = entry.Action,
                EntityName = entry.EntityName,
                EntityId = entry.EntityId,
                CreatedDate = now,
            });
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // The operation itself already committed - a trail that failed to write about
            // it must not turn that into a failure the caller sees. Logged, not swallowed.
            logger.LogError(ex,
                "Failed to persist {Count} audit log entr{Suffix} for {Request}.",
                auditTrail.Entries.Count,
                auditTrail.Entries.Count == 1 ? "y" : "ies",
                typeof(TRequest).Name);
        }

        return response;
    }
}
