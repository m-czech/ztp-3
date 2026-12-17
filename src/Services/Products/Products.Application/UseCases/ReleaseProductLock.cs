using BuildingBlocks.Application;

namespace Products.Application.UseCases;

/// <summary>Releases the cart's lock on a product (the product was removed from the cart). Idempotent.</summary>
public sealed record ReleaseProductLockCommand(Guid ProductId, Guid CartId) : ICommand;

internal sealed class ReleaseProductLockHandler(IProductRepository products) : ICommandHandler<ReleaseProductLockCommand>
{
    public Task Handle(ReleaseProductLockCommand command, CancellationToken cancellationToken) =>
        products.ReleaseAsync(command.ProductId, command.CartId, cancellationToken);
}
