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

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        // One AuditTrail per request: a handler records onto it through IAuditTrail, and
        // AuditLoggingBehavior - registered after validation, so nothing is recorded for a
        // request that never reaches its handler - reads the same instance back out once
        // the handler returns. See ADR-0102.
        services.AddScoped<AuditTrail>();
        services.AddScoped<IAuditTrail>(provider => provider.GetRequiredService<AuditTrail>());
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuditLoggingBehavior<,>));

        // Registered innermost of the two logging behaviors, closest to the handler - it
        // pattern-matches on the request type (Checkout/RegisterForEvent/AddToCart/
        // JoinWaitlist) so it costs nothing for every other request, and observes the
        // handler's own outcome directly rather than anything the behaviors above it decide.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(PurchaseAttemptLoggingBehavior<,>));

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
