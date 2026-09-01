using System.Globalization;
using System.Reflection;
using EventTicket.Application.Common.Behaviors;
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

        // FluentValidation localises its built-in messages to the culture of the machine it
        // runs on. Left alone, an identical request answers in English from one developer and
        // in Turkish from another, and no client can rely on what comes back. Pinning the
        // culture makes the API answer the same way everywhere it is run.
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.InvariantCulture;

        return services;
    }
}
