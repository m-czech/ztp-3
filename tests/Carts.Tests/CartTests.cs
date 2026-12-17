using BuildingBlocks.Domain;
using Carts.Domain;

namespace Carts.Tests;

public class CartTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    [Fact]
    public void New_cart_is_open_empty_and_expires_after_its_lifetime()
    {
        var userId = Guid.NewGuid();
        var cart = Cart.Create(userId, Now, Lifetime);

        Assert.Equal(userId, cart.UserId);
        Assert.Equal(CartStatus.Open, cart.Status);
        Assert.Empty(cart.Items);
        Assert.Equal(0m, cart.Total);
        Assert.Equal(Now + Lifetime, cart.ExpiresAt);
    }

    [Fact]
    public void Adding_products_sums_the_total_bumps_the_version_and_moves_the_expiry_to_the_lock_expiry()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now, Lifetime);
        var lockedUntil = Now.AddMinutes(20);

        cart.AddItem(Guid.NewGuid(), "Keyboard", 100.50m, Now, lockedUntil);
        cart.AddItem(Guid.NewGuid(), "Mouse", 49.50m, Now, lockedUntil);

        Assert.Equal(150m, cart.Total);
        Assert.Equal(2, cart.Version);
        Assert.Equal(lockedUntil, cart.ExpiresAt);
    }

    [Fact]
    public void The_same_product_cannot_be_added_twice()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now, Lifetime);
        var productId = Guid.NewGuid();
        cart.AddItem(productId, "Keyboard", 100m, Now, Now.AddMinutes(15));

        Assert.Throws<DomainException>(() => cart.AddItem(productId, "Keyboard", 100m, Now, Now.AddMinutes(15)));
    }

    [Fact]
    public void Removing_a_product_that_is_not_in_the_cart_fails()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now, Lifetime);

        Assert.Throws<DomainException>(() => cart.RemoveItem(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Expired_cart_cannot_be_modified()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now, Lifetime);

        Assert.Throws<DomainException>(() => cart.AddItem(Guid.NewGuid(), "Keyboard", 1m, Now + Lifetime, Now.AddHours(1)));
    }

    [Fact]
    public void Empty_cart_cannot_be_checked_out()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now, Lifetime);

        Assert.Throws<DomainException>(() => cart.CheckOut(Now));
    }

    [Fact]
    public void Checked_out_cart_has_an_order_request_and_is_closed_for_changes()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now, Lifetime);
        cart.AddItem(Guid.NewGuid(), "Keyboard", 100m, Now, Now.AddMinutes(15));

        var orderRequestId = cart.CheckOut(Now);

        Assert.Equal(CartStatus.CheckedOut, cart.Status);
        Assert.Equal(orderRequestId, cart.OrderRequestId);
        Assert.Throws<DomainException>(() => cart.AddItem(Guid.NewGuid(), "Mouse", 1m, Now, Now.AddMinutes(15)));
        Assert.Throws<DomainException>(() => cart.CheckOut(Now));
    }

    [Fact]
    public void Specifications_match_the_in_memory_rules()
    {
        var cart = Cart.Create(Guid.NewGuid(), Now, Lifetime);
        var active = CartSpecifications.Active(Now).Compile();
        var expired = CartSpecifications.Expired(Now + Lifetime).Compile();

        Assert.True(active(cart));
        Assert.True(expired(cart));
    }
}
