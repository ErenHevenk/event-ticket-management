namespace EventTicket.Application.Common.Idempotency;

/// <summary>
/// Opts a MediatR request into <c>IdempotencyBehavior</c>. A null or blank
/// <see cref="IdempotencyKey"/> behaves exactly as if the request did not implement this at
/// all - the header is optional, and the behavior is a no-op until a caller actually sends
/// one. See ADR-0313.
/// </summary>
public interface IIdempotentRequest
{
    string? IdempotencyKey { get; }
}
