namespace EventTicket.Application.Features.Categories.Dtos;

/// <summary>One entry in the shared category vocabulary.</summary>
public sealed record CategoryDto(
    Guid Id,
    string Name,

    /// <summary>
    /// The machine key for a category this product ships, or <c>null</c> for one an Admin added.
    ///
    /// A screen resolves <c>category.{slug}</c> and falls back to <see cref="Name"/> - so the
    /// ten we ship read in the viewer's language and anything typed later reads as typed. See
    /// ADR-0208; it is also what the discovery panel's icon should key on rather than matching
    /// on what the name contains.
    /// </summary>
    string? Slug);
