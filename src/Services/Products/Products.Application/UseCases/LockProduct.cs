using BuildingBlocks.Application;
using Microsoft.Extensions.Options;

namespace Products.Application.UseCases;

/// <summary>
/// Locks a product for a cart, so nobody else can put it into their cart. Idempotent: locking a product that the
/// same cart already holds just refreshes the lock.
/// </summary>
public sealed record LockProductCommand(Guid ProductId, Guid CartId) : ICommand<ProductLockResult>;

/// <param name="LockedUntil">When this lock and all other locks of the same cart expire.</param>
public sealed record ProductLockResult(Guid ProductId, string Name, decimal Price, DateTimeOffset LockedUntil);

internal sealed class LockProductHandler(IProductRepository products, TimeProvider clock, IOptions<LockOptions> options)
    : ICommandHandler<LockProductCommand, ProductLockResult>
{
    public async Task<ProductLockResult> Handle(LockProductCommand command, CancellationToken cancellationToken)
    {
        var product = await products.FindAsync(command.ProductId, cancellationToken)
                      ?? throw new NotFoundException($"Product {command.ProductId} was not found.");

        var now = clock.GetUtcNow();
        var until = now + options.Value.Duration;
        if (!await products.TryLockAsync(product.Id, command.CartId, now, until, cancellationToken))
        {
            throw new ConflictException($"Product '{product.Name}' is not available: it is locked in another cart or already sold.");
        }

        // Sliding expiry per cart: adding a product means the user is still shopping, so all products in the cart
        // stay locked for another full period and expire together with the cart.
        await products.ExtendLocksAsync(command.CartId, now, until, cancellationToken);
        return new ProductLockResult(product.Id, product.Name, product.Price, until);
    }
}
