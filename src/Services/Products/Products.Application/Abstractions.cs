using Products.Domain;

namespace Products.Application;

/// <summary>
/// Write side. Every lock operation is ONE atomic conditional statement in the database (see <see cref="Product"/>).
/// </summary>
public interface IProductRepository
{
    Task<Product?> FindAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Locks the product for the cart if <see cref="Product.CanBeLockedBy"/> holds. Returns false otherwise.</summary>
    Task<bool> TryLockAsync(Guid productId, Guid cartId, DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken);

    /// <summary>Moves the expiry of every live lock of the cart to <paramref name="until"/>.</summary>
    Task ExtendLocksAsync(Guid cartId, DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken);

    /// <summary>Removes the lock if the cart holds it; does nothing otherwise (idempotent).</summary>
    Task ReleaseAsync(Guid productId, Guid cartId, CancellationToken cancellationToken);

    /// <summary>Marks all the products as sold to the cart, or none of them if any is not purchasable by it.</summary>
    Task<bool> TryPurchaseAsync(Guid cartId, IReadOnlyCollection<Guid> productIds, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>Read side (CQRS queries).</summary>
public interface IProductReadModel
{
    Task<IReadOnlyList<ProductView>> GetAllAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<ProductView?> FindAsync(Guid productId, DateTimeOffset now, CancellationToken cancellationToken);
}

public sealed record ProductView(Guid Id, string Name, decimal Price, ProductAvailability Availability);

public sealed class LockOptions
{
    public const string SectionName = "Locks";

    /// <summary>How long a product stays locked after the last product was added to the same cart.</summary>
    public TimeSpan Duration { get; set; } = TimeSpan.FromMinutes(15);
}
