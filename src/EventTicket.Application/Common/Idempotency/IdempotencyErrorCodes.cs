namespace EventTicket.Application.Common.Idempotency;

public static class IdempotencyErrorCodes
{
    /// <summary>A second request with the same key arrived while the first was still being
    /// handled - a concurrent duplicate, not a retry of a finished one.</summary>
    public const string InFlight = "IDEMPOTENCY_KEY_IN_FLIGHT";

    /// <summary>The key was already used to completion, but this request's body does not match
    /// the one it was first claimed with.</summary>
    public const string Reused = "IDEMPOTENCY_KEY_REUSED";
}
