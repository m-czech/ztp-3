using BuildingBlocks.Application;
using Carts.Application.Abstractions;

namespace Carts.Application.UseCases;

/// <summary>"As a user I want to see the contents of my cart and its total value."</summary>
public sealed record GetCartQuery(Guid UserId, Guid CartId) : IQuery<CartView>;

/// <summary>Finds the user's currently active cart, e.g. when continuing shopping on another device.</summary>
public sealed record GetActiveCartQuery(Guid UserId) : IQuery<CartView>;

internal sealed class GetCartHandlers(ICartReadModel readModel, TimeProvider clock)
    : IQueryHandler<GetCartQuery, CartView>, IQueryHandler<GetActiveCartQuery, CartView>
{
    public async Task<CartView> Handle(GetCartQuery query, CancellationToken cancellationToken) =>
        await readModel.FindAsync(query.CartId, query.UserId, clock.GetUtcNow(), cancellationToken)
        ?? throw new NotFoundException($"Cart {query.CartId} was not found.");

    public async Task<CartView> Handle(GetActiveCartQuery query, CancellationToken cancellationToken) =>
        await readModel.FindActiveAsync(query.UserId, clock.GetUtcNow(), cancellationToken)
        ?? throw new NotFoundException("You have no active cart.");
}
