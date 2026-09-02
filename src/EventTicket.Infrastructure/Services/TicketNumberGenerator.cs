using System.Security.Cryptography;
using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Infrastructure.Services;

public sealed class TicketNumberGenerator : ITicketNumberGenerator
{
    public string Generate(DateTimeOffset issuedAt) =>
        $"EVT-{issuedAt.Year}-{RandomNumberGenerator.GetInt32(0, 1_000_000):D6}";
}
