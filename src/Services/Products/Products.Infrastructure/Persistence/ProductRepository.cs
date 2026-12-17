using Microsoft.EntityFrameworkCore;
using Products.Application;
using Products.Domain;

namespace Products.Infrastructure.Persistence;

/// <summary>
/// Each method is a single set-based statement (ExecuteUpdate), i.e. <c>UPDATE "Products" SET ... WHERE &lt;domain rule&gt;</c>.
/// The database evaluates the rule and writes the change atomically, so no check-then-act race is possible
/// between concurrent requests, regardless of how many service instances run.
/// </summary>
internal sealed class ProductRepository(ProductsDbContext db) : IProductRepository
{
    public Task<Product?> FindAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);

    public async Task<bool> TryLockAsync(
        Guid productId, Guid cartId, DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken)
    {
        var updated = await db.Products
            .Where(p => p.Id == productId)
            .Where(Product.CanBeLockedBy(cartId, now))
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.LockedByCartId, cartId).SetProperty(p => p.LockedUntil, until),
                cancellationToken);
        return updated == 1;
    }

    public Task ExtendLocksAsync(Guid cartId, DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken) =>
        db.Products
            .Where(Product.IsLockedBy(cartId, now))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.LockedUntil, until), cancellationToken);

    public Task ReleaseAsync(Guid productId, Guid cartId, CancellationToken cancellationToken) =>
        db.Products
            .Where(p => p.Id == productId && p.LockedByCartId == cartId && !p.IsSold)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.LockedByCartId, (Guid?)null).SetProperty(p => p.LockedUntil, (DateTimeOffset?)null),
                cancellationToken);

    public async Task<bool> TryPurchaseAsync(
        Guid cartId, IReadOnlyCollection<Guid> productIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ids = productIds.Distinct().ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var updated = await db.Products
            .Where(p => ids.Contains(p.Id))
            .Where(Product.CanBePurchasedBy(cartId, now))
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.IsSold, true).SetProperty(p => p.LockedUntil, (DateTimeOffset?)null),
                cancellationToken);

        if (updated != ids.Count)
        {
            return false; // disposing the transaction without committing rolls the partial purchase back
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
