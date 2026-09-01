using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Categories.Commands.CreateCategory;

public sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(CategoryRules.MaxNameLength);
    }
}
