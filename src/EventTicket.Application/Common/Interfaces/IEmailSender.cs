using EventTicket.Application.Common.Models;

namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// The boundary between this application and however outbound mail is actually delivered.
/// See ADR-0017: today's implementation writes each message to disk as a <c>.eml</c> file
/// rather than sending it, but a caller here has no way to know that, and should not need
/// to change when a real transport arrives - a mail catcher first, then a provider.
///
/// Application depends on this interface only; the transport lives entirely in
/// Infrastructure. Keep every caller's request about *what* is being sent - a recipient, a
/// subject, a body - never about how.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
