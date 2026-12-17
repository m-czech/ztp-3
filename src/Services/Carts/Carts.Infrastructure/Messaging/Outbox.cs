using System.Text.Json;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Messaging;
using Carts.Application.Abstractions;
using Carts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Carts.Infrastructure.Messaging;

public sealed class OutboxMessage
{
    public Guid Id { get; init; }

    public required string Type { get; init; }

    public required string Payload { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public DateTimeOffset? ProcessedAt { get; set; }
}

/// <summary>Adds the event to the current DbContext; it is committed together with the aggregate.</summary>
internal sealed class EfOutbox(CartsDbContext db, TimeProvider clock) : IIntegrationEventOutbox
{
    public void Enqueue(IIntegrationEvent integrationEvent) => db.OutboxMessages.Add(new OutboxMessage
    {
        Id = Guid.NewGuid(),
        Type = integrationEvent.EventType,
        Payload = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), JsonSerializerOptions.Web),
        OccurredAt = clock.GetUtcNow(),
    });
}

/// <summary>
/// Forwards committed outbox messages to RabbitMQ (at-least-once delivery; consumers are idempotent).
/// Runs in every replica of the cart service. <c>FOR UPDATE SKIP LOCKED</c> makes the replicas share the
/// work: a message being published by one replica is skipped by the others.
/// </summary>
internal sealed class OutboxPublisher(
    IServiceScopeFactory scopes, RabbitMqPublisher publisher, ILogger<OutboxPublisher> logger)
    : PeriodicBackgroundService(scopes, logger, TimeSpan.FromSeconds(1))
{
    private const int BatchSize = 50;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<CartsDbContext>();
        var clock = services.GetRequiredService<TimeProvider>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var batch = await db.OutboxMessages
            .FromSql($"""
                SELECT * FROM "OutboxMessages"
                WHERE "ProcessedAt" IS NULL
                ORDER BY "OccurredAt"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        foreach (var message in batch)
        {
            await publisher.PublishAsync(message.Type, message.Id, message.Payload, cancellationToken);
            message.ProcessedAt = clock.GetUtcNow();
            Logger.LogInformation("Published {Type} message {MessageId}", message.Type, message.Id);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
