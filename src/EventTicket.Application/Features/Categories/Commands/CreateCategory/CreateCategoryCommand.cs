using EventTicket.Application.Features.Categories.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Categories.Commands.CreateCategory;

/// <summary>Adds a category to the vocabulary. Part of the base definitions, so admin only.</summary>
public sealed record CreateCategoryCommand(string Name) : IRequest<CategoryDto>;
