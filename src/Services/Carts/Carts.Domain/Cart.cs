using System.Linq.Expressions;
using BuildingBlocks.Domain;

namespace Carts.Domain;

/// <summary>Cart lifecycle rules expressed as predicates, so persistence can evaluate them inside the database.</summary>
public static class CartSpecifications
{
    /// <summary>An open cart that can still be used.</summary>
    public static Expression<Func<Cart, bool>> Active(DateTimeOffset now) =>
        c => c.Status == CartStatus.Open && c.ExpiresAt > now;

    /// <summary>An open cart whose lifetime has passed: it was abandoned and gets deleted.</summary>
    public static Expression<Func<Cart, bool>> Expired(DateTimeOffset now) =>
        c => c.Status == CartStatus.Open && c.ExpiresAt <= now;

    /// <summary>Active carts and checked-out ones (kept as purchase history).</summary>
    public static Expression<Func<Cart, bool>> NotExpired(DateTimeOffset now) =>
        c => c.Status != CartStatus.Open || c.ExpiresAt > now;
}

public enum CartStatus
{
    Open,
    CheckedOut,
}

/// <summary>
/// Shopping cart aggregate. Owned by exactly one user (<see cref="UserId"/>); all invariants of a cart are enforced here.
/// </summary>
public sealed class Cart
{
    private readonly List<CartItem> _items = [];

    private Cart()
    {
    } // for EF Core

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public CartStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// Moment after which an open cart is abandoned and gets deleted. Every product added to the cart refreshes it
    /// to the "locked until" time granted by the product service, so the cart and the product locks expire together.
    /// </summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Identifier of the order request ("zlecenie") generated when the cart was checked out.</summary>
    public Guid? OrderRequestId { get; private set; }

    /// <summary>
    /// Optimistic concurrency token. It is incremented by EVERY state change of the aggregate
    /// (also when only the item collection changes, which is stored in a different table),
    /// so two concurrent writers based on the same version can never both succeed.
    /// See <c>OptimisticConcurrencyRetryBehavior</c> in the application layer for the full consistency story.
    /// </summary>
    public int Version { get; private set; }

    public IReadOnlyCollection<CartItem> Items => _items.AsReadOnly();

    public decimal Total => _items.Sum(i => i.UnitPrice);

    public static Cart Create(Guid userId, DateTimeOffset now, TimeSpan lifetime) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Status = CartStatus.Open,
        CreatedAt = now,
        ExpiresAt = now + lifetime,
    };

    public bool Contains(Guid productId) => _items.Exists(i => i.ProductId == productId);

    /// <summary>Validation that must pass BEFORE a product gets locked for this cart in the product service.</summary>
    public void EnsureCanAdd(Guid productId, DateTimeOffset now)
    {
        EnsureModifiable(now);
        if (Contains(productId))
        {
            throw new DomainException($"Product {productId} is already in the cart.");
        }
    }

    public void AddItem(Guid productId, string name, decimal unitPrice, DateTimeOffset now, DateTimeOffset lockedUntil)
    {
        EnsureCanAdd(productId, now);
        _items.Add(new CartItem(productId, name, unitPrice));
        ExpiresAt = lockedUntil;
        Version++;
    }

    public void RemoveItem(Guid productId, DateTimeOffset now)
    {
        EnsureModifiable(now);
        if (_items.RemoveAll(i => i.ProductId == productId) == 0)
        {
            throw new DomainException($"Product {productId} is not in the cart.");
        }
        Version++;
    }

    /// <summary>Validation that must pass BEFORE the purchase of the locked products is confirmed.</summary>
    public void EnsureCanCheckOut(DateTimeOffset now)
    {
        EnsureModifiable(now);
        if (_items.Count == 0)
        {
            throw new DomainException("An empty cart cannot be checked out.");
        }
    }

    /// <summary>Marks the cart as ready for ordering and generates the order request identifier.</summary>
    public Guid CheckOut(DateTimeOffset now)
    {
        EnsureCanCheckOut(now);
        Status = CartStatus.CheckedOut;
        OrderRequestId = Guid.NewGuid();
        Version++;
        return OrderRequestId.Value;
    }

    private void EnsureModifiable(DateTimeOffset now)
    {
        if (Status != CartStatus.Open)
        {
            throw new DomainException("The cart has already been checked out.");
        }
        if (now >= ExpiresAt)
        {
            throw new DomainException("The cart has expired.");
        }
    }
}

/// <summary>A product placed in the cart with the name and price captured when it was added.</summary>
public sealed class CartItem
{
    private CartItem()
    {
    } // for EF Core

    internal CartItem(Guid productId, string name, decimal unitPrice)
    {
        ProductId = productId;
        Name = name;
        UnitPrice = unitPrice;
    }

    public Guid ProductId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public decimal UnitPrice { get; private set; }
}
