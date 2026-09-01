using EventTicket.Application.Features.Categories.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Categories.Commands.UpdateCategory;

/// <summary>Renames a category. The events already filed under it keep pointing at it.</summary>
public sealed record UpdateCategoryCommand(Guid Id, string Name) : IRequest<CategoryDto>;
