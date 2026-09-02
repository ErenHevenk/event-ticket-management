namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Draws a candidate ticket number. Not guaranteed unique on its own - the caller checks and
/// draws again on a collision. Behind an interface so a handler test can hand it a fixed
/// sequence instead of depending on what a real CSPRNG happens to draw.
/// </summary>
public interface ITicketNumberGenerator
{
    /// <summary>"EVT-2026-482913" - readable on a printed page, not a lookup key.</summary>
    string Generate(DateTimeOffset issuedAt);
}
