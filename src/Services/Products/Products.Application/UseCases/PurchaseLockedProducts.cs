using BuildingBlocks.Application;

namespace Products.Application.UseCases;

/// <summary>
/// Turns the cart's locks into a purchase when the cart is checked out. All-or-nothing and idempotent.
/// </summary>
public sealed record PurchaseLockedProductsCommand(Guid CartId, IReadOnlyCollection<Guid> ProductIds) : ICommand;

internal sealed class PurchaseLockedProductsHandler(IProductRepository products, TimeProvider clock)
    : ICommandHandler<PurchaseLockedProductsCommand>
{
    public async Task Handle(PurchaseLockedProductsCommand command, CancellationToken cancellationToken)
    {
        if (command.ProductIds.Count == 0)
        {
            throw new ConflictException("Nothing to purchase.");
        }

        if (!await products.TryPurchaseAsync(command.CartId, command.ProductIds, clock.GetUtcNow(), cancellationToken))
        {
            throw new ConflictException(
                "Some products are no longer locked for this cart (the lock has expired or was released). " +
                "Remove them from the cart and add them again.");
        }
    }
}
