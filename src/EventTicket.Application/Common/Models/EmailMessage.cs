namespace EventTicket.Application.Common.Models;

/// <summary>
/// One outbound email, as plain text. What is being sent, never how - see
/// <see cref="Interfaces.IEmailSender"/> and ADR-0017.
/// </summary>
public sealed record EmailMessage(string To, string Subject, string Body);
