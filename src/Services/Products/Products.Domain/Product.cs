using System.Linq.Expressions;

namespace Products.Domain;

public enum ProductAvailability
{
    Available,
    Locked,
    Sold,
}

/// <summary>
/// A sellable item. Each product is a single, unique piece (e.g. a specific item in a shop's stock),
/// so at any moment it can be locked by at most one cart.
///
/// <para><b>Lock rules.</b> They are defined here as predicates (expressions) and not as methods that change state in
/// memory. The repository turns each one into a single conditional SQL statement
/// (<c>UPDATE ... SET lock WHERE &lt;rule&gt;</c>), so checking the rule and writing the lock happen atomically inside the
/// database. Two carts racing for the same product, even on different service instances, cannot both win:
/// the row lock taken by the first UPDATE makes the second one re-check the rule and find it no longer holds.</para>
///
/// <para><b>Expiry is lazy.</b> A lock whose <see cref="LockedUntil"/> has passed counts as free, so nothing has to run
/// at the 15-minute mark to release it, and a crashed cart service can never leave a product locked forever.</para>
/// </summary>
public sealed class Product
{
    private Product()
    {
    } // for EF Core

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    /// <summary>Cart holding the lock (or, once sold, the cart that bought the product).</summary>
    public Guid? LockedByCartId { get; private set; }

    public DateTimeOffset? LockedUntil { get; private set; }

    public bool IsSold { get; private set; }

    public static Product Create(Guid id, string name, decimal price) => new() { Id = id, Name = name, Price = price };

    /// <summary>Not sold and either free, already locked by the same cart (refresh) or its lock has expired.</summary>
    public static Expression<Func<Product, bool>> CanBeLockedBy(Guid cartId, DateTimeOffset now) =>
        p => !p.IsSold && (p.LockedByCartId == null || p.LockedByCartId == cartId || p.LockedUntil <= now);

    /// <summary>Holds a live (not expired) lock of the cart.</summary>
    public static Expression<Func<Product, bool>> IsLockedBy(Guid cartId, DateTimeOffset now) =>
        p => !p.IsSold && p.LockedByCartId == cartId && p.LockedUntil > now;

    /// <summary>Holds a live lock of the cart, or was already bought by it (makes confirming the purchase idempotent).</summary>
    public static Expression<Func<Product, bool>> CanBePurchasedBy(Guid cartId, DateTimeOffset now) =>
        p => p.LockedByCartId == cartId && (p.IsSold || p.LockedUntil > now);

    public ProductAvailability AvailabilityAt(DateTimeOffset now) =>
        IsSold ? ProductAvailability.Sold
        : LockedByCartId is not null && LockedUntil > now ? ProductAvailability.Locked
        : ProductAvailability.Available;
}
