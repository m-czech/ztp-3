using Products.Domain;

namespace Products.Tests;

/// <summary>
/// The lock rules are expressions executed by the database in production; here they are compiled and evaluated
/// in memory to check their semantics.
/// </summary>
public class ProductLockRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid MyCart = Guid.NewGuid();
    private static readonly Guid OtherCart = Guid.NewGuid();

    [Fact]
    public void Free_product_can_be_locked_by_any_cart()
    {
        var product = ProductBuilder.Free();

        Assert.True(CanBeLockedBy(product, MyCart));
        Assert.Equal(ProductAvailability.Available, product.AvailabilityAt(Now));
    }

    [Fact]
    public void Product_locked_by_another_cart_cannot_be_locked()
    {
        var product = ProductBuilder.LockedBy(OtherCart, until: Now.AddMinutes(5));

        Assert.False(CanBeLockedBy(product, MyCart));
        Assert.Equal(ProductAvailability.Locked, product.AvailabilityAt(Now));
    }

    [Fact]
    public void Cart_can_refresh_its_own_lock()
    {
        var product = ProductBuilder.LockedBy(MyCart, until: Now.AddMinutes(5));

        Assert.True(CanBeLockedBy(product, MyCart));
    }

    [Fact]
    public void Expired_lock_counts_as_free()
    {
        var product = ProductBuilder.LockedBy(OtherCart, until: Now);

        Assert.True(CanBeLockedBy(product, MyCart));
        Assert.Equal(ProductAvailability.Available, product.AvailabilityAt(Now));
    }

    [Fact]
    public void Sold_product_cannot_be_locked()
    {
        var product = ProductBuilder.SoldTo(OtherCart);

        Assert.False(CanBeLockedBy(product, MyCart));
        Assert.Equal(ProductAvailability.Sold, product.AvailabilityAt(Now));
    }

    [Fact]
    public void Only_a_live_lock_of_the_cart_can_be_purchased_and_purchasing_is_idempotent()
    {
        var canBePurchased = (Product p) => Product.CanBePurchasedBy(MyCart, Now).Compile()(p);

        Assert.True(canBePurchased(ProductBuilder.LockedBy(MyCart, until: Now.AddMinutes(1))));
        Assert.True(canBePurchased(ProductBuilder.SoldTo(MyCart)));
        Assert.False(canBePurchased(ProductBuilder.LockedBy(MyCart, until: Now)));
        Assert.False(canBePurchased(ProductBuilder.LockedBy(OtherCart, until: Now.AddMinutes(1))));
        Assert.False(canBePurchased(ProductBuilder.Free()));
    }

    private static bool CanBeLockedBy(Product product, Guid cartId) => Product.CanBeLockedBy(cartId, Now).Compile()(product);
}
