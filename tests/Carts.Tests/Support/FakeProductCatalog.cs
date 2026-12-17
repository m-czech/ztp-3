using System.Collections.Concurrent;
using BuildingBlocks.Application;
using Carts.Application.Abstractions;

namespace Carts.Tests.Support;

/// <summary>In-memory stand-in for the Products service, with the same lock semantics.</summary>
internal sealed class FakeProductCatalog(TimeProvider clock) : IProductCatalog
{
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<Guid, (string Name, decimal Price)> _products = new();
    private readonly ConcurrentDictionary<Guid, Guid> _locks = new(); // productId -> cartId
    private readonly ConcurrentDictionary<Guid, Guid> _sold = new(); // productId -> cartId

    public Guid AddProduct(string name, decimal price)
    {
        var id = Guid.NewGuid();
        _products[id] = (name, price);
        return id;
    }

    public Guid? LockOwner(Guid productId) => _locks.TryGetValue(productId, out var cartId) ? cartId : null;

    public bool IsSold(Guid productId) => _sold.ContainsKey(productId);

    public Task<ProductLock> LockAsync(Guid productId, Guid cartId, CancellationToken cancellationToken)
    {
        if (!_products.TryGetValue(productId, out var product))
        {
            throw new NotFoundException($"Product {productId} was not found.");
        }
        if (_sold.ContainsKey(productId) || _locks.GetOrAdd(productId, cartId) != cartId)
        {
            throw new ConflictException($"Product '{product.Name}' is not available.");
        }
        return Task.FromResult(new ProductLock(productId, product.Name, product.Price, clock.GetUtcNow() + LockDuration));
    }

    public Task ReleaseAsync(Guid productId, Guid cartId, CancellationToken cancellationToken)
    {
        _locks.TryRemove(KeyValuePair.Create(productId, cartId));
        return Task.CompletedTask;
    }

    public Task ConfirmPurchaseAsync(Guid cartId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        if (productIds.Any(id => LockOwner(id) != cartId && _sold.GetValueOrDefault(id) != cartId))
        {
            throw new ConflictException("Some products are no longer locked for this cart.");
        }
        foreach (var id in productIds)
        {
            _locks.TryRemove(id, out _);
            _sold[id] = cartId;
        }
        return Task.CompletedTask;
    }
}
