using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventTicket.Infrastructure.Email;

/// <summary>
/// Writes each message to disk as a <c>.eml</c> file instead of sending it - see ADR-0017.
/// A <c>.eml</c> opens in a mail client and looks like the email it stands in for, so the
/// flow is real end to end with only the transport swapped out. The next step, when the
/// Compose profile behind it is ready, is a mail catcher; nothing that calls
/// <see cref="IEmailSender"/> changes when that happens - that is the entire point of the
/// interface existing first.
/// </summary>
public sealed class FileEmailSender(
    IOptions<EmailOptions> options,
    IDateTimeProvider clock,
    ILogger<FileEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var directory = Path.GetFullPath(options.Value.OutputDirectory);
        Directory.CreateDirectory(directory);

        var now = clock.UtcNow;

        // Sortable by filename, and unique even when two messages land in the same second -
        // a resend, or two different callers, both write here.
        var fileName = $"{now:yyyyMMddTHHmmssfffZ}-{Guid.NewGuid():N}.eml";
        var path = Path.Combine(directory, fileName);

        var contents =
            $"""
             To: {message.To}
             Subject: {message.Subject}
             Date: {now:R}
             Content-Type: text/plain; charset=utf-8

             {message.Body}
             """;

        await File.WriteAllTextAsync(path, contents, cancellationToken);

        logger.LogInformation("Wrote an email to {Path} instead of sending it (ADR-0017).", path);
    }
}
