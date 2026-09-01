using EventTicket.Application.Features.Categories.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Categories.Queries.GetCategories;

/// <summary>
/// The whole vocabulary, alphabetical. Not paged: it is a handful of rows that fills a
/// dropdown and a filter bar, and paging it would only make both harder to use.
/// </summary>
public sealed record GetCategoriesQuery : IRequest<IReadOnlyCollection<CategoryDto>>;
