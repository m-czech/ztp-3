using System.Globalization;

namespace Orders.Domain;

/// <summary>A message for the user, delivered to their notification inbox.</summary>
public sealed class Notification
{
    private Notification()
    {
    } // for EF Core

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid OrderId { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>"I want to be notified that the fulfillment of my order has started."</summary>
    public static Notification FulfillmentStarted(Order order, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        UserId = order.UserId,
        OrderId = order.Id,
        CreatedAt = now,
        Message = string.Create(
            CultureInfo.InvariantCulture,
            $"Your order {order.Id} is being processed: {order.Lines.Count} product(s), total {order.Total:0.00}."),
    };
}
