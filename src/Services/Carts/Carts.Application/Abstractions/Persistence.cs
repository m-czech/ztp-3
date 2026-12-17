using BuildingBlocks.Application;
using Carts.Domain;

namespace Carts.Application.Abstractions;

/// <summary>Write-side access to cart aggregates.</summary>
public interface ICartRepository
{
    Task<Cart?> FindAsync(Guid cartId, CancellationToken cancellationToken);

    Task<bool> HasActiveCartAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Cart cart);

    /// <summary>Deletes open carts whose lifetime has passed. Returns the number of deleted carts.</summary>
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>Atomically persists all changes made in the current use case (aggregate + outbox messages).</summary>
public interface IUnitOfWork
{
    /// <exception cref="ConcurrencyConflictException">Another request modified the same cart in the meantime.</exception>
    Task CommitAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The cart was changed by a concurrent request after it had been loaded by this one (optimistic concurrency).
/// Handled by <see cref="Behaviors.OptimisticConcurrencyRetryBehavior{TRequest,TResponse}"/>.
/// </summary>
public sealed class ConcurrencyConflictException(Exception? inner = null)
    : ConflictException("The cart was modified concurrently. Please retry.", inner);

public static class CartRepositoryExtensions
{
    /// <summary>
    /// Loads a cart that belongs to the given user. User isolation: a cart owned by somebody else is reported
    /// as "not found", so one user can neither modify nor even detect the carts of other users.
    /// </summary>
    public static async Task<Cart> GetOwnedAsync(
        this ICartRepository carts, Guid cartId, Guid userId, CancellationToken cancellationToken)
    {
        var cart = await carts.FindAsync(cartId, cancellationToken);
        return cart is not null && cart.UserId == userId
            ? cart
            : throw new NotFoundException($"Cart {cartId} was not found.");
    }
}
