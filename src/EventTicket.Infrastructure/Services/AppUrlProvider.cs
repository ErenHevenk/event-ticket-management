using EventTicket.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;

namespace EventTicket.Infrastructure.Services;

public sealed class AppUrlProvider(IConfiguration configuration) : IAppUrlProvider
{
    public string FrontendBaseUrl =>
        (configuration["App:FrontendBaseUrl"] ?? "http://localhost:4200").TrimEnd('/');
}
