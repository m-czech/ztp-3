using BuildingBlocks.Application;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Products.Application;
using Products.Application.UseCases;
using Products.Domain;

namespace Products.Tests;

/// <summary>Use cases tested directly, without a server or a database.</summary>
public class ProductUseCaseTests
{
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly StubProductRepository _repository = new();
    private readonly Guid _cart = Guid.NewGuid();

    [Fact]
    public async Task Locking_returns_the_product_data_and_a_15_minute_expiry_shared_by_the_whole_cart()
    {
        var product = _repository.Product = ProductBuilder.Free(price: 349.99m);

        var result = await LockHandler().Handle(new LockProductCommand(product.Id, _cart), CancellationToken.None);

        var expectedUntil = _clock.GetUtcNow() + LockDuration;
        Assert.Equal(new ProductLockResult(product.Id, product.Name, 349.99m, expectedUntil), result);
        Assert.Equal((product.Id, _cart, expectedUntil), _repository.Locked);
        Assert.Equal((_cart, expectedUntil), _repository.Extended);
    }

    [Fact]
    public async Task Locking_an_unavailable_product_is_a_conflict_and_extends_nothing()
    {
        var product = _repository.Product = ProductBuilder.Free();
        _repository.LockSucceeds = false;

        await Assert.ThrowsAsync<ConflictException>(() => LockHandler().Handle(new LockProductCommand(product.Id, _cart), CancellationToken.None));
        Assert.Null(_repository.Extended);
    }

    [Fact]
    public async Task Locking_an_unknown_product_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => LockHandler().Handle(new LockProductCommand(Guid.NewGuid(), _cart), CancellationToken.None));
    }

    [Fact]
    public async Task Purchase_fails_when_any_lock_is_gone()
    {
        _repository.PurchaseSucceeds = false;
        var handler = new PurchaseLockedProductsHandler(_repository, _clock);

        await Assert.ThrowsAsync<ConflictException>(() =>
            handler.Handle(new PurchaseLockedProductsCommand(_cart, [Guid.NewGuid()]), CancellationToken.None));
    }

    private LockProductHandler LockHandler() =>
        new(_repository, _clock, Options.Create(new LockOptions { Duration = LockDuration }));

    private sealed class StubProductRepository : IProductRepository
    {
        public Product? Product { get; set; }

        public bool LockSucceeds { get; set; } = true;

        public bool PurchaseSucceeds { get; set; } = true;

        public (Guid ProductId, Guid CartId, DateTimeOffset Until)? Locked { get; private set; }

        public (Guid CartId, DateTimeOffset Until)? Extended { get; private set; }

        public Task<Product?> FindAsync(Guid productId, CancellationToken cancellationToken) =>
            Task.FromResult(Product?.Id == productId ? Product : null);

        public Task<bool> TryLockAsync(Guid productId, Guid cartId, DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken)
        {
            if (LockSucceeds)
            {
                Locked = (productId, cartId, until);
            }
            return Task.FromResult(LockSucceeds);
        }

        public Task ExtendLocksAsync(Guid cartId, DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken)
        {
            Extended = (cartId, until);
            return Task.CompletedTask;
        }

        public Task ReleaseAsync(Guid productId, Guid cartId, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TryPurchaseAsync(Guid cartId, IReadOnlyCollection<Guid> productIds, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult(PurchaseSucceeds);
    }
}
