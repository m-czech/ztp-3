using BuildingBlocks.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Orders.Application;
using Orders.Application.UseCases;
using Orders.Domain;

namespace Orders.Tests;

/// <summary>Use cases tested directly with in-memory fakes, without a server, database or message broker.</summary>
public class OrderUseCaseTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly InMemoryOrders _store = new();

    [Fact]
    public async Task Order_request_starts_fulfillment_and_notifies_the_user()
    {
        var command = Request();

        await Handler().Handle(command, CancellationToken.None);

        var order = Assert.Single(_store.Orders);
        Assert.Equal(command.OrderRequestId, order.Id);
        Assert.Equal(OrderStatus.InFulfillment, order.Status);
        Assert.Equal(150.50m, order.Total);

        var notification = Assert.Single(_store.Notifications);
        Assert.Equal(command.UserId, notification.UserId);
        Assert.Equal(order.Id, notification.OrderId);
        Assert.Contains("is being processed", notification.Message);
        Assert.Contains("150.50", notification.Message);
        Assert.Equal(1, _store.Commits);
    }

    [Fact]
    public async Task Redelivered_order_request_is_processed_only_once()
    {
        var command = Request();

        await Handler().Handle(command, CancellationToken.None);
        await Handler().Handle(command, CancellationToken.None);

        Assert.Single(_store.Orders);
        Assert.Single(_store.Notifications);
    }

    [Fact]
    public async Task Order_request_without_products_is_invalid()
    {
        var command = Request() with { Lines = [] };

        await Assert.ThrowsAsync<DomainException>(() => Handler().Handle(command, CancellationToken.None));
        Assert.Empty(_store.Orders);
    }

    private static StartOrderFulfillmentCommand Request() => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        [new(Guid.NewGuid(), "Keyboard", 100.50m), new(Guid.NewGuid(), "Mouse", 50m)]);

    private StartOrderFulfillmentHandler Handler() =>
        new(_store, _store, _store, _clock, NullLogger<StartOrderFulfillmentHandler>.Instance);

    private sealed class InMemoryOrders : IOrderRepository, INotificationInbox, IUnitOfWork
    {
        private readonly List<Order> _pendingOrders = [];
        private readonly List<Notification> _pendingNotifications = [];

        public List<Order> Orders { get; } = [];

        public List<Notification> Notifications { get; } = [];

        public int Commits { get; private set; }

        public Task<bool> ExistsAsync(Guid orderId, CancellationToken cancellationToken) =>
            Task.FromResult(Orders.Exists(o => o.Id == orderId));

        public void Add(Order order) => _pendingOrders.Add(order);

        public void Add(Notification notification) => _pendingNotifications.Add(notification);

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            Orders.AddRange(_pendingOrders);
            Notifications.AddRange(_pendingNotifications);
            _pendingOrders.Clear();
            _pendingNotifications.Clear();
            Commits++;
            return Task.CompletedTask;
        }
    }
}
