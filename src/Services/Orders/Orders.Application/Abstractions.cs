using Orders.Domain;

namespace Orders.Application;

public interface IOrderRepository
{
    Task<bool> ExistsAsync(Guid orderId, CancellationToken cancellationToken);

    void Add(Order order);
}

/// <summary>The user's notification inbox (read by the user via GET /api/notifications).</summary>
public interface INotificationInbox
{
    void Add(Notification notification);
}

/// <summary>Commits the order and its notification atomically.</summary>
public interface IUnitOfWork
{
    Task CommitAsync(CancellationToken cancellationToken);
}

/// <summary>Read side (CQRS queries). Results are always filtered by the owning user.</summary>
public interface IOrderReadModel
{
    Task<IReadOnlyList<OrderView>> GetUserOrdersAsync(Guid userId, CancellationToken cancellationToken);

    Task<OrderView?> FindAsync(Guid orderId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<NotificationView>> GetUserNotificationsAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed record OrderView(
    Guid Id, Guid CartId, OrderStatus Status, decimal Total, DateTimeOffset CreatedAt, IReadOnlyList<OrderLineView> Lines);

public sealed record OrderLineView(Guid ProductId, string Name, decimal UnitPrice);

public sealed record NotificationView(Guid Id, Guid OrderId, string Message, DateTimeOffset CreatedAt);
