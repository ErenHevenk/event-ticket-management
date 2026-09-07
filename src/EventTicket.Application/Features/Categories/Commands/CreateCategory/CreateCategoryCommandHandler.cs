using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Categories.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Categories.Commands.CreateCategory;

public sealed class CreateCategoryCommandHandler(IApplicationDbContext context)
    : IRequestHandler<CreateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        var name = CategoryRules.Normalize(request.Name);

        // CategoryRules.NameEquals says what "the same category" means, but it cannot be
        // translated to SQL, so the comparison is spelled out here in the terms the
        // provider understands. The unique index catches an exact-case race; this check is
        // what turns "Software" against an existing "software" into a 409 rather than a row.
        var comparable = name.ToLower();

        if (await context.Categories.AnyAsync(c => c.Name.ToLower() == comparable, cancellationToken))
        {
            throw new ConflictException($"A category named '{name}' already exists.");
        }

        var category = new Category { Name = name };

        context.Categories.Add(category);
        await context.SaveChangesAsync(cancellationToken);

        return new CategoryDto(category.Id, category.Name, category.Slug);
    }
}
