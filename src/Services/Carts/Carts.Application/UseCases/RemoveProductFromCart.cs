using BuildingBlocks.Application;
using Carts.Application.Abstractions;

namespace Carts.Application.UseCases;

/// <summary>"As a user I want to remove a product from the cart to correct it before ordering."</summary>
public sealed record RemoveProductFromCartCommand(Guid UserId, Guid CartId, Guid ProductId) : ICommand;

internal sealed class RemoveProductFromCartHandler(
    ICartRepository carts, IProductCatalog products, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<RemoveProductFromCartCommand>
{
    public async Task Handle(RemoveProductFromCartCommand command, CancellationToken cancellationToken)
    {
        var cart = await carts.GetOwnedAsync(command.CartId, command.UserId, cancellationToken);
        cart.RemoveItem(command.ProductId, clock.GetUtcNow());
        await unitOfWork.CommitAsync(cancellationToken);

        // The lock is released only after the removal is committed, so a product is never unlocked while it is
        // still in the cart. If the release fails, the lock simply expires with the cart.
        await products.ReleaseAsync(command.ProductId, cart.Id, cancellationToken);
    }
}
