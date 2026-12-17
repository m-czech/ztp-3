using Products.Domain;

namespace Products.Tests;

/// <summary>
/// Builds products in a given lock state. In production that state is only ever written by the database
/// (atomic UPDATE statements), so the tests set the private properties directly.
/// </summary>
internal static class ProductBuilder
{
    public static Product Free(decimal price = 100m) => Product.Create(Guid.NewGuid(), "Keyboard", price);

    public static Product LockedBy(Guid cartId, DateTimeOffset until) =>
        With(Free(), (nameof(Product.LockedByCartId), cartId), (nameof(Product.LockedUntil), until));

    public static Product SoldTo(Guid cartId) =>
        With(Free(), (nameof(Product.LockedByCartId), cartId), (nameof(Product.IsSold), true));

    private static Product With(Product product, params (string Property, object Value)[] values)
    {
        foreach (var (property, value) in values)
        {
            typeof(Product).GetProperty(property)!.SetValue(product, value);
        }
        return product;
    }
}
