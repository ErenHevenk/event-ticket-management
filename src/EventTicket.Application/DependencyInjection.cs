using System.Globalization;
using System.Reflection;
using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.Tickets.Common;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers everything Application owns: the MediatR pipeline, its behaviors, and every
    /// validator in this assembly. Infrastructure and API add their own pieces separately.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(configuration =>
            configuration.RegisterServicesFromAssembly(assembly));

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        // Registered outermost of the whole pipeline - a request a validator refuses (a
        // tampered quantity, a party over the personal cap) never reaches ValidationBehavior's
        // own next(), so this has to sit above it to see that attempt at all. Costs nothing for
        // every request type it does not recognise; see the class's own doc comment for why
        // outermost is also the right place once a replay under an idempotency key exists.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(PurchaseAttemptLoggingBehavior<,>));

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        // Claims or replays an Idempotency-Key before anything else runs, for the requests
        // that opt in via IIdempotentRequest - registered after validation (an invalid request
        // never claims a key) and before AuditLoggingBehavior (a replayed response never
        // records a second audit entry for the same purchase). See ADR-0313.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotencyBehavior<,>));

        // One AuditTrail per request: a handler records onto it through IAuditTrail, and
        // AuditLoggingBehavior - registered after validation, so nothing is recorded for a
        // request that never reaches its handler - reads the same instance back out once
        // the handler returns. See ADR-0102.
        services.AddScoped<AuditTrail>();
        services.AddScoped<IAuditTrail>(provider => provider.GetRequiredService<AuditTrail>());
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuditLoggingBehavior<,>));

        // FluentValidation localises its built-in messages to the culture of the machine it
        // runs on. Left alone, an identical request answers in English from one developer and
        // in Turkish from another, and no client can rely on what comes back. Pinning the
        // culture makes the API answer the same way everywhere it is run.
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.InvariantCulture;

        // Was EmptyAttendeeDistributionSource (Situation 101 - every event looked like it
        // asked for nothing) until both halves it was waiting on existed: the event's own
        // field set (#77) and ticket attendee snapshots (#78, ADR-0306).
        services.AddScoped<IAttendeeDistributionSource, TicketAttendeeDistributionSource>();

        // Was EmptyTicketRevenueSource until Ticket.PricePaid existed (#108, ADR-0307) - same
        // "both halves it was waiting on" shape as the distribution source just above.
        services.AddScoped<ITicketRevenueSource, TicketRevenueSource>();

        return services;
    }
}
