using Microsoft.EntityFrameworkCore;
using Products.Domain;

namespace Products.Infrastructure.Persistence;

/// <summary>Demo catalog with predictable ids (00000000-0000-0000-0000-000000000001 ... 0030).</summary>
public static class ProductCatalogSeed
{
    private static readonly (string Name, decimal Price)[] Items =
    [
        ("Mechanical keyboard", 349.99m),
        ("Wireless mouse", 129.00m),
        ("27-inch 4K monitor", 1599.00m),
        ("USB-C docking station", 499.50m),
        ("Noise-cancelling headphones", 899.00m),
        ("Webcam 1080p", 219.90m),
        ("Laptop stand", 149.00m),
        ("External SSD 1 TB", 459.00m),
        ("Desk lamp", 99.99m),
        ("Ergonomic chair", 1299.00m),
        ("Microphone", 389.00m),
        ("Mouse pad XL", 59.90m),
        ("Standing desk", 1899.00m),
        ("Bluetooth speaker", 279.00m),
        ("Graphics tablet", 649.00m),
        ("USB microphone arm", 119.00m),
        ("Portable monitor 15-inch", 899.90m),
        ("Wi-Fi 7 router", 1149.00m),
        ("Smart LED strip", 89.90m),
        ("HDMI 2.1 cable", 49.90m),
        ("Power bank 20000 mAh", 159.00m),
        ("Mechanical numpad", 139.00m),
        ("Monitor light bar", 199.00m),
        ("Cable management kit", 69.00m),
        ("Wireless charger", 99.00m),
        ("Gaming controller", 299.00m),
        ("Streaming deck", 749.00m),
        ("Office headset", 329.00m),
        ("Document camera", 539.00m),
        ("Surge protector", 129.90m),
    ];

    public static Guid IdOf(int number) => new($"00000000-0000-0000-0000-{number:D12}");

    public static async Task SeedAsync(ProductsDbContext db, CancellationToken cancellationToken)
    {
        if (await db.Products.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Products.AddRange(Items.Select((item, index) => Product.Create(IdOf(index + 1), item.Name, item.Price)));
        await db.SaveChangesAsync(cancellationToken);
    }
}
