namespace EventTicket.Application.Features.Ai.Dtos;

/// <summary>
/// Why an assist could not be produced. The caller turns this into a message the organizer
/// can act on, and the surrounding operation carries on regardless.
/// </summary>
public enum AiFailureReason
{
    /// <summary>No provider is configured. The feature is simply switched off.</summary>
    Disabled = 1,

    /// <summary>The provider did not answer inside the deadline.</summary>
    Timeout = 2,

    /// <summary>The provider answered, but with an error or something unparseable.</summary>
    ProviderError = 3,

    /// <summary>The provider asked us to slow down.</summary>
    RateLimited = 4,

    /// <summary>The provider answered successfully but the text was empty.</summary>
    EmptyResponse = 5,

    /// <summary>There was nothing worth sending, e.g. a summary was asked for with no comments.</summary>
    NothingToProcess = 6
}

/// <summary>
/// The outcome of one assist. The AI path is expected to fail sometimes - a timeout is a
/// normal Tuesday, not an exceptional condition - so failure is a value the caller reads,
/// not an exception it has to catch. That is what keeps a dead provider from taking the
/// event form or the feedback list down with it.
/// </summary>
public sealed record AiResult
{
    private AiResult(bool isSuccess, string? text, AiFailureReason? failureReason)
    {
        IsSuccess = isSuccess;
        Text = text;
        FailureReason = failureReason;
    }

    public bool IsSuccess { get; }

    /// <summary>The generated text. Non-null exactly when <see cref="IsSuccess"/> is true.</summary>
    public string? Text { get; }

    /// <summary>Non-null exactly when <see cref="IsSuccess"/> is false.</summary>
    public AiFailureReason? FailureReason { get; }

    public static AiResult Success(string text) => new(true, text, null);

    public static AiResult Failure(AiFailureReason reason) => new(false, null, reason);
}
