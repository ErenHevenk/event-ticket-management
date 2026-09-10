namespace EventTicket.Application.Features.Cities.Dtos;

/// <summary>
/// One province, for the pickers that offer them.
/// </summary>
/// <param name="Ordinal">
/// The row number of the Ministry's alphabetical list, and the order this comes in.
///
/// <b>Not a vehicle plate code.</b> It was documented as one until #179: the source list is
/// alphabetical and numbered as an index, and that index was read as a plate code. The two
/// agree for the first four provinces and diverge from Aksaray on - İstanbul is 34 on a car
/// and 40 here. Nothing shows this to anybody, and nothing should until it is the real thing.
/// </param>
/// <param name="Name">What to show, and what to send back as a venue's city.</param>
/// <param name="Slug">
/// Lower-case ASCII. On the wire so a screen can match what somebody is typing without
/// re-implementing the Turkish folding rules that ADR-0210 exists to get right once.
/// </param>
public sealed record CityDto(int Ordinal, string Name, string Slug);
