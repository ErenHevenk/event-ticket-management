using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Categories.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Categories.Commands.UpdateCategory;

public sealed class UpdateCategoryCommandHandler(IApplicationDbContext context)
    : IRequestHandler<UpdateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await context.Categories
            .SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), request.Id);

        var name = CategoryRules.Normalize(request.Name);
        var comparable = name.ToLower();

        // Excluding the row being edited, so re-saving a category without touching its name
        // - or only changing its casing - is not reported as a collision with itself.
        var takenByAnother = await context.Categories
            .AnyAsync(c => c.Id != category.Id && c.Name.ToLower() == comparable, cancellationToken);

        if (takenByAnother)
        {
            throw new ConflictException($"A category named '{name}' already exists.");
        }

        category.Name = name;

        await context.SaveChangesAsync(cancellationToken);

        return new CategoryDto(category.Id, category.Name, category.Slug);
    }
}
