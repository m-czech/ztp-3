using Microsoft.EntityFrameworkCore;
using Orders.Application;
using Orders.Domain;

namespace Orders.Infrastructure.Persistence;

internal sealed class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public Task<bool> ExistsAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.Orders.AnyAsync(o => o.Id == orderId, cancellationToken);

    public void Add(Order order) => db.Orders.Add(order);
}

internal sealed class NotificationInbox(OrdersDbContext db) : INotificationInbox
{
    public void Add(Notification notification) => db.Notifications.Add(notification);
}

internal sealed class OrderReadModel(OrdersDbContext db) : IOrderReadModel
{
    public async Task<IReadOnlyList<OrderView>> GetUserOrdersAsync(Guid userId, CancellationToken cancellationToken) =>
        await Project(db.Orders.Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt))
            .ToListAsync(cancellationToken);

    public Task<OrderView?> FindAsync(Guid orderId, Guid userId, CancellationToken cancellationToken) =>
        Project(db.Orders.Where(o => o.Id == orderId && o.UserId == userId)).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationView>> GetUserNotificationsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationView(n.Id, n.OrderId, n.Message, n.CreatedAt))
            .ToListAsync(cancellationToken);

    private static IQueryable<OrderView> Project(IQueryable<Order> orders) =>
        orders.AsNoTracking().Select(o => new OrderView(
            o.Id,
            o.CartId,
            o.Status,
            o.Total,
            o.CreatedAt,
            o.Lines.OrderBy(l => l.Name).Select(l => new OrderLineView(l.ProductId, l.Name, l.UnitPrice)).ToList()));
}
