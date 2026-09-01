using FluentValidation;

namespace EventTicket.Application.Features.Ai.Commands.GenerateAiDescription;

public sealed class GenerateAiDescriptionCommandValidator : AbstractValidator<GenerateAiDescriptionCommand>
{
    /// <summary>Caps exist so a caller cannot push an essay through the provider on our key.</summary>
    public const int MaxTitleLength = 200;
    public const int MaxCategoryLength = 100;
    public const int MaxTargetAudienceLength = 200;
    public const int MaxNotesLength = 1000;

    public GenerateAiDescriptionCommandValidator()
    {
        RuleFor(command => command.Title)
            .NotEmpty()
            .MaximumLength(MaxTitleLength);

        RuleFor(command => command.Category)
            .NotEmpty()
            .MaximumLength(MaxCategoryLength);

        RuleFor(command => command.TargetAudience)
            .MaximumLength(MaxTargetAudienceLength);

        RuleFor(command => command.DurationHours)
            .InclusiveBetween(1, 24)
            .When(command => command.DurationHours.HasValue);

        RuleFor(command => command.Notes)
            .MaximumLength(MaxNotesLength);
    }
}
