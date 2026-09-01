namespace EventTicket.Application.Features.Categories.Dtos;

/// <summary>One entry in the shared category vocabulary.</summary>
public sealed record CategoryDto(Guid Id, string Name);
