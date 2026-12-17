using Carts.Domain;

namespace Carts.Application.Abstractions;

/// <summary>
/// Read side of CQRS: queries go straight to optimized, non-tracking projections and never load aggregates.
/// Expired open carts are treated as non-existent even before the cleanup job deletes them.
/// </summary>
public interface ICartReadModel
{
    Task<CartView?> FindAsync(Guid cartId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<CartView?> FindActiveAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}

public sealed record CartView(
    Guid Id,
    CartStatus Status,
    DateTimeOffset ExpiresAt,
    Guid? OrderRequestId,
    IReadOnlyList<CartItemView> Items,
    decimal Total);

public sealed record CartItemView(Guid ProductId, string Name, decimal UnitPrice);
