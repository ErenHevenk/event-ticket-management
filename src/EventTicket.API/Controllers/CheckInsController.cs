using EventTicket.API.Common;
using EventTicket.Application.Features.CheckIn.Commands.ValidateAndCheckIn;
using EventTicket.Application.Features.CheckIn.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

[Authorize]
[Route("api/check-ins")]
public sealed class CheckInsController : ApiControllerBase
{
    /// <summary>
    /// Validates a QR token (or a typed ticket number) and admits the holder.
    /// The scanner is taken from the token, not from the body.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.StaffOrAdmin)]
    [ProducesResponseType(typeof(CheckInResultDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CheckInResultDto>> CheckIn(
        [FromBody] ValidateAndCheckInRequest request,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(
            new ValidateAndCheckInCommand(request.QrToken),
            cancellationToken);

        return Created($"/api/check-ins/{result.Id}", result);
    }
}

/// <summary>
/// The scanned or typed value. The scanner comes from the token, so there is no staff id
/// in here.
/// </summary>
public sealed record ValidateAndCheckInRequest(string QrToken);
