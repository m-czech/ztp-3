namespace Carts.Application.Abstractions;

/// <summary>
/// Port to the Products service (implemented over HTTP in the infrastructure layer).
/// The products domain owns the product locks; see README, section "Product locking - where and why".
/// All operations are idempotent, so they may safely be retried.
/// </summary>
public interface IProductCatalog
{
    /// <summary>Locks the product for the cart (or refreshes the lock this cart already holds).</summary>
    /// <exception cref="BuildingBlocks.Application.NotFoundException">The product does not exist.</exception>
    /// <exception cref="BuildingBlocks.Application.ConflictException">The product is locked by another cart or sold.</exception>
    Task<ProductLock> LockAsync(Guid productId, Guid cartId, CancellationToken cancellationToken);

    /// <summary>Releases the lock if it is held by the cart; does nothing otherwise.</summary>
    Task ReleaseAsync(Guid productId, Guid cartId, CancellationToken cancellationToken);

    /// <summary>Turns the locks held by the cart into a purchase. All-or-nothing.</summary>
    /// <exception cref="BuildingBlocks.Application.ConflictException">Some of the products are no longer locked by the cart.</exception>
    Task ConfirmPurchaseAsync(Guid cartId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
}

/// <param name="LockedUntil">The lock (and every other lock held by the same cart) expires at this moment.</param>
public sealed record ProductLock(Guid ProductId, string Name, decimal Price, DateTimeOffset LockedUntil);
