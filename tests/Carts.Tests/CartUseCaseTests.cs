using System.Text.Json;
using BuildingBlocks.Application;
using BuildingBlocks.Domain;
using Carts.Application.Abstractions;
using Carts.Application.UseCases;
using Carts.Domain;
using Carts.Tests.Support;

namespace Carts.Tests;

public class CartUseCaseTests : IAsyncLifetime
{
    private readonly CartsTestHost _host = new();
    private readonly Guid _user = Guid.NewGuid();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task Created_cart_is_empty_with_zero_total()
    {
        var cartId = await _host.SendAsync(new CreateCartCommand(_user));

        var cart = await _host.SendAsync(new GetCartQuery(_user, cartId));

        Assert.Equal(CartStatus.Open, cart.Status);
        Assert.Empty(cart.Items);
        Assert.Equal(0m, cart.Total);
    }

    [Fact]
    public async Task User_cannot_have_two_active_carts()
    {
        await _host.SendAsync(new CreateCartCommand(_user));

        await Assert.ThrowsAsync<ConflictException>(() => _host.SendAsync(new CreateCartCommand(_user)));
    }

    [Fact]
    public async Task Added_products_are_locked_and_shown_with_the_total()
    {
        var cartId = await _host.SendAsync(new CreateCartCommand(_user));
        var keyboard = _host.Products.AddProduct("Keyboard", 349.99m);
        var mouse = _host.Products.AddProduct("Mouse", 129.01m);

        await _host.SendAsync(new AddProductToCartCommand(_user, cartId, keyboard));
        await _host.SendAsync(new AddProductToCartCommand(_user, cartId, mouse));

        var cart = await _host.SendAsync(new GetCartQuery(_user, cartId));
        Assert.Equal(479.00m, cart.Total);
        Assert.Equal(["Keyboard", "Mouse"], cart.Items.Select(i => i.Name));
        Assert.Equal(cartId, _host.Products.LockOwner(keyboard));
        Assert.Equal(cartId, _host.Products.LockOwner(mouse));
    }

    [Fact]
    public async Task Product_locked_in_another_users_cart_cannot_be_added()
    {
        var otherUser = Guid.NewGuid();
        var myCart = await _host.SendAsync(new CreateCartCommand(_user));
        var otherCart = await _host.SendAsync(new CreateCartCommand(otherUser));
        var keyboard = _host.Products.AddProduct("Keyboard", 100m);
        await _host.SendAsync(new AddProductToCartCommand(otherUser, otherCart, keyboard));

        await Assert.ThrowsAsync<ConflictException>(() => _host.SendAsync(new AddProductToCartCommand(_user, myCart, keyboard)));

        Assert.Empty((await _host.SendAsync(new GetCartQuery(_user, myCart))).Items);
    }

    [Fact]
    public async Task Users_are_isolated_from_each_others_carts()
    {
        var intruder = Guid.NewGuid();
        var cartId = await _host.SendAsync(new CreateCartCommand(_user));
        var keyboard = _host.Products.AddProduct("Keyboard", 100m);

        await Assert.ThrowsAsync<NotFoundException>(() => _host.SendAsync(new GetCartQuery(intruder, cartId)));
        await Assert.ThrowsAsync<NotFoundException>(() => _host.SendAsync(new AddProductToCartCommand(intruder, cartId, keyboard)));
        await Assert.ThrowsAsync<NotFoundException>(() => _host.SendAsync(new CheckOutCartCommand(intruder, cartId)));
    }

    [Fact]
    public async Task Removed_product_leaves_the_cart_and_its_lock_is_released()
    {
        var cartId = await _host.SendAsync(new CreateCartCommand(_user));
        var keyboard = _host.Products.AddProduct("Keyboard", 100m);
        await _host.SendAsync(new AddProductToCartCommand(_user, cartId, keyboard));

        await _host.SendAsync(new RemoveProductFromCartCommand(_user, cartId, keyboard));

        Assert.Empty((await _host.SendAsync(new GetCartQuery(_user, cartId))).Items);
        Assert.Null(_host.Products.LockOwner(keyboard));
    }

    [Fact]
    public async Task Checkout_buys_the_products_and_generates_an_order_request()
    {
        var cartId = await _host.SendAsync(new CreateCartCommand(_user));
        var keyboard = _host.Products.AddProduct("Keyboard", 100m);
        await _host.SendAsync(new AddProductToCartCommand(_user, cartId, keyboard));

        var orderRequestId = await _host.SendAsync(new CheckOutCartCommand(_user, cartId));

        var cart = await _host.SendAsync(new GetCartQuery(_user, cartId));
        Assert.Equal(CartStatus.CheckedOut, cart.Status);
        Assert.Equal(orderRequestId, cart.OrderRequestId);
        Assert.True(_host.Products.IsSold(keyboard));

        var message = Assert.Single(await _host.GetOutboxAsync());
        Assert.Equal(CartCheckedOutIntegrationEvent.Name, message.Type);
        var orderRequest = JsonSerializer.Deserialize<CartCheckedOutIntegrationEvent>(message.Payload, JsonSerializerOptions.Web)!;
        Assert.Equal(orderRequestId, orderRequest.OrderRequestId);
        Assert.Equal(_user, orderRequest.UserId);
        Assert.Equal(100m, orderRequest.Total);
        Assert.Equal(keyboard, Assert.Single(orderRequest.Items).ProductId);
    }

    [Fact]
    public async Task Empty_cart_cannot_be_checked_out()
    {
        var cartId = await _host.SendAsync(new CreateCartCommand(_user));

        await Assert.ThrowsAsync<DomainException>(() => _host.SendAsync(new CheckOutCartCommand(_user, cartId)));
        Assert.Empty(await _host.GetOutboxAsync());
    }

    [Fact]
    public async Task Cart_expires_15_minutes_after_the_last_product_was_added()
    {
        var cartId = await _host.SendAsync(new CreateCartCommand(_user));
        var keyboard = _host.Products.AddProduct("Keyboard", 100m);
        var mouse = _host.Products.AddProduct("Mouse", 50m);

        _host.Clock.Advance(TimeSpan.FromMinutes(10));
        await _host.SendAsync(new AddProductToCartCommand(_user, cartId, keyboard)); // expiry moves to t+25 min

        _host.Clock.Advance(TimeSpan.FromMinutes(10)); // t+20: still alive thanks to the add
        Assert.Single((await _host.SendAsync(new GetCartQuery(_user, cartId))).Items);

        _host.Clock.Advance(TimeSpan.FromMinutes(5)); // t+25: expired
        await Assert.ThrowsAsync<NotFoundException>(() => _host.SendAsync(new GetCartQuery(_user, cartId)));
        await Assert.ThrowsAsync<DomainException>(() => _host.SendAsync(new AddProductToCartCommand(_user, cartId, mouse)));
        await _host.SendAsync(new CreateCartCommand(_user)); // the user may start over
    }
}
