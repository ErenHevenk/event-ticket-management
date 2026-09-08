namespace EventTicket.Application.Common.Exceptions;

/// <summary>
/// The request is well formed but collides with the current state of the system: a sold-out
/// event, a second registration, a ticket already scanned. Mapped to 409.
/// </summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string message, string? errorCode = null)
        : this(message, errorCode, null)
    {
    }

    public ConflictException(
        string message,
        string? errorCode,
        IReadOnlyDictionary<string, object?>? extensions)
        : base(message)
    {
        ErrorCode = errorCode;
        Extensions = extensions ?? EmptyExtensions;
    }

    private static readonly IReadOnlyDictionary<string, object?> EmptyExtensions =
        new Dictionary<string, object?>();

    /// <summary>
    /// A stable machine-readable reason, when the caller has to branch on why it was
    /// refused (a door scanner playing a different sound for "already used" vs "cancelled").
    /// Absent on conflicts that only need the message.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Extra fields to put on the <c>ProblemDetails</c>, for a caller that needs to know
    /// <i>which</i> thing was refused rather than only why.
    ///
    /// <para>
    /// The mechanism lives here and the vocabulary lives in the feature, the same split
    /// <see cref="ErrorCode"/> already has: <c>Common</c> knows a conflict may name what it
    /// collided with, and <c>Features/Tickets</c> decides that the name is <c>eventId</c>.
    /// Nothing here is a debugging channel - **every key is part of the published contract**
    /// and belongs in <c>docs/API_CONTRACTS.md</c> beside the endpoint that can raise it.
    /// </para>
    ///
    /// <para>
    /// It exists because one request can refuse on behalf of one of several subjects.
    /// Registering for a single event does not need it - the caller named the event in the
    /// URL. A checkout that registers a cart of several events in one call does: "Registration
    /// is not open for this event" identifies the reason and not the line, and a screen cannot
    /// point at the row that failed.
    /// </para>
    /// </summary>
    public IReadOnlyDictionary<string, object?> Extensions { get; }
}
