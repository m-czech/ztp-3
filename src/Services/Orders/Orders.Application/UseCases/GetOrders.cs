using BuildingBlocks.Application;

namespace Orders.Application.UseCases;

public sealed record GetMyOrdersQuery(Guid UserId) : IQuery<IReadOnlyList<OrderView>>;

public sealed record GetOrderQuery(Guid UserId, Guid OrderId) : IQuery<OrderView>;

public sealed record GetMyNotificationsQuery(Guid UserId) : IQuery<IReadOnlyList<NotificationView>>;

internal sealed class GetOrdersHandlers(IOrderReadModel readModel)
    : IQueryHandler<GetMyOrdersQuery, IReadOnlyList<OrderView>>,
      IQueryHandler<GetOrderQuery, OrderView>,
      IQueryHandler<GetMyNotificationsQuery, IReadOnlyList<NotificationView>>
{
    public Task<IReadOnlyList<OrderView>> Handle(GetMyOrdersQuery query, CancellationToken cancellationToken) =>
        readModel.GetUserOrdersAsync(query.UserId, cancellationToken);

    public async Task<OrderView> Handle(GetOrderQuery query, CancellationToken cancellationToken) =>
        await readModel.FindAsync(query.OrderId, query.UserId, cancellationToken)
        ?? throw new NotFoundException($"Order {query.OrderId} was not found (it may still be waiting to be processed).");

    public Task<IReadOnlyList<NotificationView>> Handle(GetMyNotificationsQuery query, CancellationToken cancellationToken) =>
        readModel.GetUserNotificationsAsync(query.UserId, cancellationToken);
}
