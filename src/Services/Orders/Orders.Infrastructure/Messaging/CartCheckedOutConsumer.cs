using System.Text.Json;
using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Messaging;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Orders.Application.UseCases;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Orders.Infrastructure.Messaging;

/// <summary>
/// The orders service's own view of the "cart checked out" message. The JSON contract is the only thing shared with
/// the cart service; no code is shared, so the two domains can be developed and deployed independently.
/// </summary>
internal sealed record CartCheckedOutMessage(Guid OrderRequestId, Guid CartId, Guid UserId, List<CartCheckedOutMessage.Line> Items)
{
    public sealed record Line(Guid ProductId, string Name, decimal UnitPrice);

    public StartOrderFulfillmentCommand ToCommand() => new(
        OrderRequestId, CartId, UserId, Items.Select(i => new StartOrderFulfillmentCommand.Line(i.ProductId, i.Name, i.UnitPrice)).ToList());
}

/// <summary>
/// Consumes order requests from a durable queue. When several order-service instances run, they compete for
/// messages on the same queue (horizontal scaling). A message is acknowledged only after the order is committed.
/// </summary>
internal sealed class CartCheckedOutConsumer(
    RabbitMqConnectionProvider rabbit, IServiceScopeFactory scopes, ILogger<CartCheckedOutConsumer> logger)
    : BackgroundService
{
    private const string QueueName = "orders.cart-checked-out";
    private const string RoutingKey = "cart.checked-out";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connection = await rabbit.GetConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await rabbit.DeclareExchangeAsync(channel, stoppingToken);
        await channel.QueueDeclareAsync(QueueName, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(QueueName, rabbit.Options.Exchange, RoutingKey, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, stoppingToken);
        await channel.BasicConsumeAsync(QueueName, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Listening for order requests on queue {Queue}", QueueName);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        try
        {
            var message = JsonSerializer.Deserialize<CartCheckedOutMessage>(delivery.Body.Span, JsonSerializerOptions.Web)
                          ?? throw new JsonException("Empty message.");
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(message.ToCommand(), cancellationToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or DomainException)
        {
            // Invalid forever, retrying would not help: drop it (a dead-letter queue would be the production choice).
            logger.LogError(ex, "Rejecting invalid message {MessageId}", delivery.BasicProperties.MessageId);
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Transient problem (e.g. database unavailable): put it back to be delivered again.
            logger.LogWarning(ex, "Processing of message {MessageId} failed, it will be redelivered", delivery.BasicProperties.MessageId);
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken);
        }
    }
}
