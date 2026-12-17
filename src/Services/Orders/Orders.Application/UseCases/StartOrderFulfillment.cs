using BuildingBlocks.Application;
using Microsoft.Extensions.Logging;
using Orders.Domain;

namespace Orders.Application.UseCases;

/// <summary>Creates an order from an order request and notifies the user that its fulfillment has started.</summary>
public sealed record StartOrderFulfillmentCommand(
    Guid OrderRequestId, Guid CartId, Guid UserId, IReadOnlyList<StartOrderFulfillmentCommand.Line> Lines) : ICommand
{
    public sealed record Line(Guid ProductId, string Name, decimal UnitPrice);
}

internal sealed class StartOrderFulfillmentHandler(
    IOrderRepository orders,
    INotificationInbox notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<StartOrderFulfillmentHandler> logger) : ICommandHandler<StartOrderFulfillmentCommand>
{
    public async Task Handle(StartOrderFulfillmentCommand command, CancellationToken cancellationToken)
    {
        // Messages are delivered at least once, so the same request may arrive twice: it is processed only once.
        if (await orders.ExistsAsync(command.OrderRequestId, cancellationToken))
        {
            logger.LogInformation("Order request {OrderId} has already been processed, skipping", command.OrderRequestId);
            return;
        }

        var now = clock.GetUtcNow();
        var order = Order.StartFulfillment(
            command.OrderRequestId,
            command.CartId,
            command.UserId,
            command.Lines.Select(l => new OrderLine(l.ProductId, l.Name, l.UnitPrice)).ToList(),
            now);
        var notification = Notification.FulfillmentStarted(order, now);

        orders.Add(order);
        notifications.Add(notification);
        await unitOfWork.CommitAsync(cancellationToken);

        logger.LogInformation("Notified user {UserId}: {Message}", notification.UserId, notification.Message);
    }
}
