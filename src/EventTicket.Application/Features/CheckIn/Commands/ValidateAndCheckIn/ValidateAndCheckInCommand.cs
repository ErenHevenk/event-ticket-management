using EventTicket.Application.Features.CheckIn.Dtos;
using MediatR;

namespace EventTicket.Application.Features.CheckIn.Commands.ValidateAndCheckIn;

/// <summary>
/// Admits the holder of a ticket. The scanner is taken from the bearer token, never from
/// the body, so a staff member cannot check someone in under somebody else's name.
///
/// <paramref name="QrToken"/> is the scanned value or the typed fallback: either the
/// opaque QR secret or the human-readable ticket number.
/// </summary>
public sealed record ValidateAndCheckInCommand(string QrToken) : IRequest<CheckInResultDto>;
