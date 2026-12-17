using Carts.Application.Abstractions;
using Carts.Domain;
using Microsoft.EntityFrameworkCore;

namespace Carts.Infrastructure.Persistence;

internal sealed class CartRepository(CartsDbContext db) : ICartRepository
{
    public Task<Cart?> FindAsync(Guid cartId, CancellationToken cancellationToken) =>
        db.Carts.FirstOrDefaultAsync(c => c.Id == cartId, cancellationToken);

    public Task<bool> HasActiveCartAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Carts.Where(c => c.UserId == userId).AnyAsync(CartSpecifications.Active(now), cancellationToken);

    public void Add(Cart cart) => db.Carts.Add(cart);

    // A single set-based DELETE (items are removed by the FK cascade). Idempotent, so it is safe when every
    // replica of the service runs the cleanup job at the same time.
    public Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Carts.Where(CartSpecifications.Expired(now)).ExecuteDeleteAsync(cancellationToken);
}
