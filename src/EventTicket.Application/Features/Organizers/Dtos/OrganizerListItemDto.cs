namespace EventTicket.Application.Features.Organizers.Dtos;

/// <summary>One row of the Admin's organizer directory - see GetOrganizersQueryHandler.</summary>
public sealed record OrganizerListItemDto(
    Guid Id,
    string Name,
    string? OrganizationName,
    string Email,
    string? Phone,
    DateTimeOffset CreatedDate,
    bool IsApproved);
