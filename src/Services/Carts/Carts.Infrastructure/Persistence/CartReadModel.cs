using Carts.Application.Abstractions;
using Carts.Domain;
using Microsoft.EntityFrameworkCore;

namespace Carts.Infrastructure.Persistence;

/// <summary>Query side: projects straight into view DTOs with a single non-tracking SQL query.</summary>
internal sealed class CartReadModel(CartsDbContext db) : ICartReadModel
{
    public Task<CartView?> FindAsync(Guid cartId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        FirstViewAsync(
            db.Carts.Where(c => c.Id == cartId && c.UserId == userId).Where(CartSpecifications.NotExpired(now)),
            cancellationToken);

    public Task<CartView?> FindActiveAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        FirstViewAsync(
            db.Carts.Where(c => c.UserId == userId).Where(CartSpecifications.Active(now)).OrderByDescending(c => c.CreatedAt),
            cancellationToken);

    private static Task<CartView?> FirstViewAsync(IQueryable<Cart> carts, CancellationToken cancellationToken) =>
        carts.AsNoTracking()
            .Select(c => new CartView(
                c.Id,
                c.Status,
                c.ExpiresAt,
                c.OrderRequestId,
                c.Items.OrderBy(i => i.Name).Select(i => new CartItemView(i.ProductId, i.Name, i.UnitPrice)).ToList(),
                c.Items.Sum(i => i.UnitPrice)))
            .FirstOrDefaultAsync(cancellationToken);
}
