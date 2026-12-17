using BuildingBlocks.Application;
using Carts.Application.Abstractions;

namespace Carts.Application.UseCases;

/// <summary>"As a user I want to add a product to the cart." The product becomes locked for this cart.</summary>
public sealed record AddProductToCartCommand(Guid UserId, Guid CartId, Guid ProductId) : ICommand;

internal sealed class AddProductToCartHandler(
    ICartRepository carts, IProductCatalog products, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<AddProductToCartCommand>
{
    public async Task Handle(AddProductToCartCommand command, CancellationToken cancellationToken)
    {
        var cart = await carts.GetOwnedAsync(command.CartId, command.UserId, cancellationToken);
        cart.EnsureCanAdd(command.ProductId, clock.GetUtcNow());

        // 1. Lock the product first, so nobody else can take it. Locking is idempotent: on a concurrency retry
        //    the same cart just refreshes the lock it already holds.
        var productLock = await products.LockAsync(command.ProductId, cart.Id, cancellationToken);

        // 2. Record it in the cart; the price is captured at this moment.
        cart.AddItem(productLock.ProductId, productLock.Name, productLock.Price, clock.GetUtcNow(), productLock.LockedUntil);
        await unitOfWork.CommitAsync(cancellationToken);
    }
}
