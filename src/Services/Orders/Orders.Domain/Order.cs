using BuildingBlocks.Domain;

namespace Orders.Domain;

public enum OrderStatus
{
    InFulfillment,
}

/// <summary>An order created from an order request (a checked-out cart). Independent of the cart domain.</summary>
public sealed class Order
{
    private readonly List<OrderLine> _lines = [];

    private Order()
    {
    } // for EF Core

    public Guid Id { get; private set; }

    /// <summary>Reference to the originating cart (an id only, no dependency on the cart domain).</summary>
    public Guid CartId { get; private set; }

    public Guid UserId { get; private set; }

    public OrderStatus Status { get; private set; }

    public decimal Total { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<OrderLine> Lines => _lines.AsReadOnly();

    /// <param name="orderId">Id of the order request; reusing it makes processing the same request twice detectable.</param>
    public static Order StartFulfillment(
        Guid orderId, Guid cartId, Guid userId, IReadOnlyCollection<OrderLine> lines, DateTimeOffset now)
    {
        if (lines.Count == 0)
        {
            throw new DomainException("An order must contain at least one product.");
        }

        var order = new Order
        {
            Id = orderId,
            CartId = cartId,
            UserId = userId,
            Status = OrderStatus.InFulfillment,
            CreatedAt = now,
            Total = lines.Sum(l => l.UnitPrice),
        };
        order._lines.AddRange(lines);
        return order;
    }
}

public sealed class OrderLine
{
    private OrderLine()
    {
    } // for EF Core

    public OrderLine(Guid productId, string name, decimal unitPrice)
    {
        ProductId = productId;
        Name = name;
        UnitPrice = unitPrice;
    }

    public Guid ProductId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public decimal UnitPrice { get; private set; }
}
