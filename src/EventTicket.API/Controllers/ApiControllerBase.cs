using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// Shared base for the controllers. Everything a controller does here is: bind the request,
/// send it through MediatR, and give the result an HTTP status. No business logic.
/// </summary>
[ApiController]
[Route("api")]
public abstract class ApiControllerBase : ControllerBase
{
    private ISender? _sender;

    protected ISender Sender =>
        _sender ??= HttpContext.RequestServices.GetRequiredService<ISender>();
}
