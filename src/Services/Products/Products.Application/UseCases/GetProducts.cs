using BuildingBlocks.Application;

namespace Products.Application.UseCases;

public sealed record GetProductsQuery : IQuery<IReadOnlyList<ProductView>>;

public sealed record GetProductQuery(Guid ProductId) : IQuery<ProductView>;

internal sealed class GetProductsHandlers(IProductReadModel readModel, TimeProvider clock)
    : IQueryHandler<GetProductsQuery, IReadOnlyList<ProductView>>, IQueryHandler<GetProductQuery, ProductView>
{
    public Task<IReadOnlyList<ProductView>> Handle(GetProductsQuery query, CancellationToken cancellationToken) =>
        readModel.GetAllAsync(clock.GetUtcNow(), cancellationToken);

    public async Task<ProductView> Handle(GetProductQuery query, CancellationToken cancellationToken) =>
        await readModel.FindAsync(query.ProductId, clock.GetUtcNow(), cancellationToken)
        ?? throw new NotFoundException($"Product {query.ProductId} was not found.");
}
