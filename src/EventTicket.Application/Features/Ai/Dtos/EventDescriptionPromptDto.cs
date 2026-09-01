namespace EventTicket.Application.Features.Ai.Dtos;

/// <summary>
/// The structured inputs an organizer fills in before asking for a description draft.
/// Deliberately a set of named fields rather than a free-form prompt string: the browser
/// describes the event, the backend decides what to ask the provider.
/// </summary>
public sealed record EventDescriptionPromptDto
{
    public required string Title { get; init; }

    public required string Category { get; init; }

    /// <summary>Who the event is for, e.g. "Junior Developers".</summary>
    public string? TargetAudience { get; init; }

    /// <summary>Planned length in hours, used to set the tone of the draft.</summary>
    public int? DurationHours { get; init; }

    /// <summary>A few keywords or bullet points from the organizer. Length-capped before use.</summary>
    public string? Notes { get; init; }
}
