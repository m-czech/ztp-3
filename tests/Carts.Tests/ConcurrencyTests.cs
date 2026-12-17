using Carts.Application.UseCases;
using Carts.Tests.Support;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Carts.Tests;

/// <summary>Starts one throw-away PostgreSQL container for the test class (skipped if Docker is not available).</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string? ConnectionString { get; private set; }

    public string? UnavailableReason { get; private set; }

    public async Task InitializeAsync()
    {
        try
        {
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }
        catch (Exception ex)
        {
            UnavailableReason = $"PostgreSQL test container could not be started (is Docker running?): {ex.Message}";
        }
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();
}

/// <summary>
/// The "operational consistency" requirement, verified against a real PostgreSQL. Its transactions are what make
/// the version check atomic (EF Core InMemory has no transactions, so it cannot verify this guarantee).
/// </summary>
public class ConcurrencyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Many devices add and remove products in the same cart at the same time. Every request runs in its own scope
    /// and DbContext (like requests served by different service instances), so they really race on the same cart row.
    /// Optimistic concurrency and retries must leave every single operation visible in the final cart.
    /// </summary>
    [SkippableFact]
    public async Task Concurrent_adds_and_removes_from_many_devices_are_never_lost()
    {
        Skip.If(postgres.ConnectionString is null, postgres.UnavailableReason);
        var database = $"carts_{Guid.NewGuid():N}";
        await using var host = new CartsTestHost(o => o.UseNpgsql($"{postgres.ConnectionString};Database={database}"));
        await host.EnsureDatabaseCreatedAsync();
        var user = Guid.NewGuid();

        var cartId = await host.SendAsync(new CreateCartCommand(user));
        var initial = Enumerable.Range(1, 10).Select(i => host.Products.AddProduct($"Initial {i:D2}", 1m)).ToList();
        foreach (var productId in initial)
        {
            await host.SendAsync(new AddProductToCartCommand(user, cartId, productId));
        }
        var added = Enumerable.Range(1, 30).Select(i => host.Products.AddProduct($"Added {i:D2}", 2m)).ToList();

        // 30 adds and 10 removes, all at the same time, in random order
        var operations = added.Select(id => (IRequest)new AddProductToCartCommand(user, cartId, id))
            .Concat(initial.Select(id => new RemoveProductFromCartCommand(user, cartId, id)))
            .OrderBy(_ => Random.Shared.Next())
            .Select(command => Task.Run(() => host.SendAsync(command)))
            .ToList();
        await Task.WhenAll(operations);

        var cart = await host.SendAsync(new GetCartQuery(user, cartId));
        Assert.Equal(added.Order(), cart.Items.Select(i => i.ProductId).Order());
        Assert.Equal(60m, cart.Total);
        Assert.All(initial, id => Assert.Null(host.Products.LockOwner(id)));
    }
}
