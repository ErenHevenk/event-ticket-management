using EventTicket.API.Common;
using EventTicket.Application.Features.Categories.Commands.CreateCategory;
using EventTicket.Application.Features.Categories.Commands.UpdateCategory;
using EventTicket.Application.Features.Categories.Dtos;
using EventTicket.Application.Features.Categories.Queries.GetCategories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// The category vocabulary. An admin maintains it; anybody at all reads it, signed in or
/// not, because it fills the event form's dropdown and the participant list's filter - and a
/// list somebody cannot narrow is not a front door. The read is reference data the product
/// ships (ADR-0208); it says nothing about any person.
/// </summary>
[Authorize]
[Route("api/categories")]
public sealed class CategoriesController : ApiControllerBase
{
    /// <summary>
    /// Every category, alphabetical. Open to anonymous callers. Not paged - it is a dropdown,
    /// not a list screen.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyCollection<CategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<CategoryDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        var categories = await Sender.Send(new GetCategoriesQuery(), cancellationToken);

        return Ok(categories);
    }

    /// <summary>Adds a category. <b>Admin only.</b> Answers 409 on a name that already exists.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Create(
        [FromBody] CreateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var category = await Sender.Send(new CreateCategoryCommand(request.Name), cancellationToken);

        return CreatedAtAction(nameof(GetAll), null, category);
    }

    /// <summary>Renames a category. <b>Admin only.</b></summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Update(
        Guid id,
        [FromBody] UpdateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var category = await Sender.Send(new UpdateCategoryCommand(id, request.Name), cancellationToken);

        return Ok(category);
    }
}

/// <summary>The create body.</summary>
public sealed record CreateCategoryRequest(string Name);

/// <summary>The rename body. The category comes from the route, so there is no id in here.</summary>
public sealed record UpdateCategoryRequest(string Name);
