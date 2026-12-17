using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace BuildingBlocks.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";

    /// <summary>Topic exchange on which services publish their integration events.</summary>
    public string Exchange { get; set; } = "shop.events";
}

/// <summary>One long-lived AMQP connection per process (connections are expensive, channels are cheap).</summary>
public sealed class RabbitMqConnectionProvider(IOptions<RabbitMqOptions> options, ILogger<RabbitMqConnectionProvider> logger)
    : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqOptions Options => options.Value;

    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var factory = new ConnectionFactory
            {
                HostName = Options.HostName,
                Port = Options.Port,
                UserName = Options.UserName,
                Password = Options.Password,
                AutomaticRecoveryEnabled = true,
            };
            while (_connection is null)
            {
                try
                {
                    _connection = await factory.CreateConnectionAsync(cancellationToken);
                }
                catch (BrokerUnreachableException ex)
                {
                    logger.LogWarning("RabbitMQ not reachable yet ({Error}), retrying...", ex.Message);
                    await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
                }
            }
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task DeclareExchangeAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.ExchangeDeclareAsync(Options.Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
        _lock.Dispose();
    }
}

public static class RabbitMqServiceCollectionExtensions
{
    public static IServiceCollection AddRabbitMq(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<RabbitMqConnectionProvider>();
        return services;
    }
}
