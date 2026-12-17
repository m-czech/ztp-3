using System.Text;
using RabbitMQ.Client;

namespace BuildingBlocks.Infrastructure.Messaging;

/// <summary>Publishes JSON messages to the shared topic exchange with publisher confirmations.</summary>
public sealed class RabbitMqPublisher(RabbitMqConnectionProvider connections) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1); // a channel must not be used by several threads at once
    private IChannel? _channel;

    /// <summary>
    /// Completes only after the broker has confirmed the message, so the caller may mark it as sent.
    /// <c>mandatory: true</c> makes a message that no queue is bound for fail instead of being silently dropped.
    /// The outbox then keeps it and retries later.
    /// </summary>
    public async Task PublishAsync(string routingKey, Guid messageId, string jsonPayload, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            _channel ??= await CreateChannelAsync(cancellationToken);
            var properties = new BasicProperties
            {
                MessageId = messageId.ToString(),
                Type = routingKey,
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
            };
            await _channel.BasicPublishAsync(
                connections.Options.Exchange, routingKey, mandatory: true, properties,
                Encoding.UTF8.GetBytes(jsonPayload), cancellationToken);
        }
        catch
        {
            await ResetChannelAsync();
            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IChannel> CreateChannelAsync(CancellationToken cancellationToken)
    {
        var connection = await connections.GetConnectionAsync(cancellationToken);
        var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await connections.DeclareExchangeAsync(channel, cancellationToken);
        return channel;
    }

    private async Task ResetChannelAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetChannelAsync();
        _lock.Dispose();
    }
}
