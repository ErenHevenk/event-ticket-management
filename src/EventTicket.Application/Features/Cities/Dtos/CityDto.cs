namespace EventTicket.Application.Features.Cities.Dtos;

/// <summary>
/// One province, for the pickers that offer them.
/// </summary>
/// <param name="PlateCode">The official 1-81 numbering, and the order the list comes in.</param>
/// <param name="Name">What to show, and what to send back as a venue's city.</param>
/// <param name="Slug">
/// Lower-case ASCII. On the wire so a screen can match what somebody is typing without
/// re-implementing the Turkish folding rules that ADR-0210 exists to get right once.
/// </param>
public sealed record CityDto(int PlateCode, string Name, string Slug);
