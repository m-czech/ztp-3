using Carts.Application;
using Carts.Application.Abstractions;
using Carts.Infrastructure;
using Carts.Infrastructure.Messaging;
using Carts.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Carts.Tests.Support;

/// <summary>
/// Runs the real use cases (mediator pipeline + handlers + EF Core mapping) with a fake products service.
/// No web server. The database is EF Core InMemory by default; pass another provider (e.g. a PostgreSQL
/// test container) when the test relies on real database transactions.
/// </summary>
internal sealed class CartsTestHost : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    public CartsTestHost(Action<DbContextOptionsBuilder>? configureDb = null)
    {
        Products = new FakeProductCatalog(Clock);
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IProductCatalog>(Products);
        services.AddCartsApplication();
        services.AddCartsPersistence(configureDb ?? (o => o.UseInMemoryDatabase(databaseName, databaseRoot)));
        _services = services.BuildServiceProvider(validateScopes: true);
    }

    public async Task EnsureDatabaseCreatedAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CartsDbContext>().Database.EnsureCreatedAsync();
    }

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    public FakeProductCatalog Products { get; }

    /// <summary>
    /// Each call runs in its own DI scope with its own DbContext, exactly like a separate HTTP request
    /// (e.g. from another device, handled by another service instance).
    /// </summary>
    public async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    public async Task SendAsync(IRequest request)
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    public async Task<List<OutboxMessage>> GetOutboxAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CartsDbContext>().OutboxMessages.ToListAsync();
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
