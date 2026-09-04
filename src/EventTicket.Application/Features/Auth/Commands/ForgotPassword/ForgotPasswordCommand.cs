using MediatR;

namespace EventTicket.Application.Features.Auth.Commands.ForgotPassword;

/// <summary>
/// Always answers the same way regardless of whether the address exists - see the handler
/// and ADR-0103. The caller is told a reset email was sent if one matched, never which.
/// </summary>
public sealed record ForgotPasswordCommand(string Email) : IRequest;
