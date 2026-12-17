using Microsoft.EntityFrameworkCore;
using Products.Application;
using Products.Domain;

namespace Products.Infrastructure.Persistence;

internal sealed class ProductReadModel(ProductsDbContext db) : IProductReadModel
{
    public async Task<IReadOnlyList<ProductView>> GetAllAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var products = await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(cancellationToken);
        return products.Select(p => ToView(p, now)).ToList();
    }

    public async Task<ProductView?> FindAsync(Guid productId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);
        return product is null ? null : ToView(product, now);
    }

    private static ProductView ToView(Product product, DateTimeOffset now) =>
        new(product.Id, product.Name, product.Price, product.AvailabilityAt(now));
}
