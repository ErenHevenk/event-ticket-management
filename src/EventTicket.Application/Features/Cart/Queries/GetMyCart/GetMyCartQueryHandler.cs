using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Cart.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Cart.Queries.GetMyCart;

public sealed class GetMyCartQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetMyCartQuery, CartDto>
{
    public Task<CartDto> Handle(GetMyCartQuery request, CancellationToken cancellationToken) =>
        CartReader.ReadAsync(context, currentUser.RequireUserId(), cancellationToken);
}
